namespace AlvorKit;

/// <summary>Verifies machine format, exports, dynamic dependencies, and live ABI version of a built profiler binary.</summary>
/// <param name="processRunner">Process runner used to invoke native inspection tools.</param>
internal class ProfilerArtifactVerifier(IProcessRunner processRunner)
{
    private const string AbiExportName = "alvorkit_interception_get_abi_version";

    /// <summary>Delegate matching the unmanaged Cdecl ABI-version probe exported by the profiler.</summary>
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate uint GetAbiVersionDelegate();

    /// <summary>Verifies the built profiler binary at <paramref name="libraryPath"/> for <paramref name="runtimeIdentifier"/>.</summary>
    public async Task VerifyAsync(string libraryPath, string runtimeIdentifier, string workingDirectory)
    {
        var resolvedPath = Path.GetFullPath(libraryPath);

        if (!File.Exists(resolvedPath))
            throw new FileNotFoundException($"Profiler library was not found: {resolvedPath}", resolvedPath);

        var (machine, exports, dependencies) = runtimeIdentifier switch
        {
            "win-x64" => await InspectWindowsAsync(resolvedPath, workingDirectory),
            "osx-arm64" => await InspectMacAsync(resolvedPath, workingDirectory),
            "linux-x64" or "linux-arm64" => await InspectLinuxAsync(resolvedPath, runtimeIdentifier, workingDirectory),
            _ => throw new ArgumentException($"Unsupported profiler runtime identifier '{runtimeIdentifier}'.", nameof(runtimeIdentifier)),
        };
        var abiVersion = ReadAbiVersion(resolvedPath);

        if (abiVersion != ProfilerArtifactParser.ExpectedAbiVersion)
        {
            throw new InvalidOperationException(
                $"Profiler library reports ABI version {abiVersion} instead of {ProfilerArtifactParser.ExpectedAbiVersion}.");
        }

        Console.WriteLine("Profiler artifact verified:");
        Console.WriteLine($"  path: {resolvedPath}");
        Console.WriteLine($"  machine: {machine}");
        Console.WriteLine($"  ABI: {abiVersion}");
        Console.WriteLine($"  exports: {exports.Count}");
        Console.WriteLine($"  dependencies: {string.Join(", ", dependencies)}");
    }

    /// <summary>Loads <paramref name="libraryPath"/> and invokes <c>alvorkit_interception_get_abi_version</c>.</summary>
    internal static uint ReadAbiVersion(string libraryPath)
    {
        var handle = NativeLibrary.Load(libraryPath);

        try
        {
            var export = NativeLibrary.GetExport(handle, AbiExportName);
            var probe = Marshal.GetDelegateForFunctionPointer<GetAbiVersionDelegate>(export);

            return probe();
        }
        finally
        {
            NativeLibrary.Free(handle);
        }
    }

    private async Task<(string Machine, IReadOnlyList<string> Exports, IReadOnlyList<string> Dependencies)> InspectWindowsAsync(
        string libraryPath,
        string workingDirectory)
    {
        var dumpbin = await FindDumpbinAsync(workingDirectory);
        var headers = await processRunner.CaptureAsync(new(dumpbin, ["/nologo", "/headers", libraryPath], workingDirectory));

        if (!headers.Contains("8664 machine (x64)", StringComparison.Ordinal))
            throw new InvalidOperationException("Profiler DLL is not a Windows x64 PE image.");

        var exportOutput = await processRunner.CaptureAsync(new(dumpbin, ["/nologo", "/exports", libraryPath], workingDirectory));
        var exports = ProfilerArtifactParser.ParseDumpbinExports(exportOutput);
        var depOutput = await processRunner.CaptureAsync(new(dumpbin, ["/nologo", "/dependents", libraryPath], workingDirectory));
        var dependencies = ProfilerArtifactParser.ParseDumpbinDependencies(depOutput);
        ProfilerArtifactParser.AssertExactValues("exports", ProfilerArtifactParser.ExpectedExports, exports);
        ProfilerArtifactParser.AssertAllowedValues("dependencies", ProfilerArtifactParser.AllowedDependencies("win-x64"), dependencies);

        return ("Windows x64", exports, dependencies);
    }

    private async Task<(string Machine, IReadOnlyList<string> Exports, IReadOnlyList<string> Dependencies)> InspectLinuxAsync(
        string libraryPath,
        string runtimeIdentifier,
        string workingDirectory)
    {
        var (expectedMachine, machineLabel) = runtimeIdentifier == "linux-x64"
            ? ("Advanced Micro Devices X86-64", "Linux x64")
            : ("AArch64", "Linux Arm64");
        var headers = await processRunner.CaptureAsync(new("readelf", ["-h", libraryPath], workingDirectory));

        if (!Regex.IsMatch(headers, @"Class:\s+ELF64")
            || !Regex.IsMatch(headers, $@"Machine:\s+{Regex.Escape(expectedMachine)}"))
            throw new InvalidOperationException($"Profiler shared library is not a {machineLabel} ELF image.");

        var exportOutput = await processRunner.CaptureAsync(
            new("nm", ["--dynamic", "--defined-only", "--format=posix", libraryPath], workingDirectory));
        var exports = ProfilerArtifactParser.ParseNmExports(exportOutput);
        var depOutput = await processRunner.CaptureAsync(new("readelf", ["-d", libraryPath], workingDirectory));
        var dependencies = ProfilerArtifactParser.ParseElfDependencies(depOutput);
        ProfilerArtifactParser.AssertExactValues("exports", ProfilerArtifactParser.ExpectedExports, exports);
        ProfilerArtifactParser.AssertAllowedValues(
            "dependencies",
            ProfilerArtifactParser.AllowedDependencies(runtimeIdentifier),
            dependencies);

        return (machineLabel, exports, dependencies);
    }

    private async Task<(string Machine, IReadOnlyList<string> Exports, IReadOnlyList<string> Dependencies)> InspectMacAsync(
        string libraryPath,
        string workingDirectory)
    {
        var architectures = (await processRunner.CaptureAsync(new("lipo", ["-archs", libraryPath], workingDirectory))).Trim();

        if (!string.Equals(architectures, "arm64", StringComparison.Ordinal))
            throw new InvalidOperationException("Profiler dynamic library is not an exact macOS Arm64 image.");

        var fileOutput = await processRunner.CaptureAsync(new("file", [libraryPath], workingDirectory));

        if (!fileOutput.Contains("Mach-O 64-bit dynamically linked shared library arm64", StringComparison.Ordinal))
            throw new InvalidOperationException("Profiler dynamic library is not a 64-bit macOS Arm64 Mach-O shared library.");

        var exportOutput = await processRunner.CaptureAsync(new("nm", ["-gUj", libraryPath], workingDirectory));
        var exports = ProfilerArtifactParser.ParseMacExports(exportOutput);
        var depOutput = await processRunner.CaptureAsync(new("otool", ["-l", libraryPath], workingDirectory));
        var dependencies = ProfilerArtifactParser.ParseMacDependencies(depOutput);
        ProfilerArtifactParser.AssertExactValues("exports", ProfilerArtifactParser.ExpectedExports, exports);
        ProfilerArtifactParser.AssertAllowedValues("dependencies", ProfilerArtifactParser.AllowedDependencies("osx-arm64"), dependencies);

        return ("macOS Arm64", exports, dependencies);
    }

    private async Task<string> FindDumpbinAsync(string workingDirectory)
    {
        var onPath = FindOnPath("dumpbin.exe");

        if (onPath != null)
            return onPath;

        var programFilesX86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        var vswhere = Path.Combine(programFilesX86, "Microsoft Visual Studio", "Installer", "vswhere.exe");

        if (!File.Exists(vswhere))
            throw new InvalidOperationException("vswhere.exe was not found and dumpbin.exe is not on PATH.");

        string[] vswhereArgs =
        [
            "-latest",
            "-products",
            "*",
            "-requires",
            "Microsoft.VisualStudio.Component.VC.Tools.x86.x64",
            "-property",
            "installationPath",
        ];
        var installPath = (await processRunner.CaptureAsync(new(vswhere, vswhereArgs, workingDirectory))).Trim();

        if (string.IsNullOrWhiteSpace(installPath))
            throw new InvalidOperationException("No Visual Studio installation with the x64 C++ toolset was found.");

        var msvcRoot = Path.Combine(installPath, "VC", "Tools", "MSVC");

        if (Directory.Exists(msvcRoot))
        {
            var candidate = Directory.EnumerateDirectories(msvcRoot)
                .OrderByDescending(dir => dir, StringComparer.OrdinalIgnoreCase)
                .Select(dir => Path.Combine(dir, "bin", "Hostx64", "x64", "dumpbin.exe"))
                .FirstOrDefault(File.Exists);

            if (candidate != null)
                return candidate;
        }

        throw new InvalidOperationException($"dumpbin.exe was not found under '{msvcRoot}'.");
    }

    private static string? FindOnPath(string executableName)
    {
        var pathVar = Environment.GetEnvironmentVariable("PATH");

        if (string.IsNullOrWhiteSpace(pathVar))
            return null;

        foreach (var dir in pathVar.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            var candidate = Path.Combine(dir.Trim(), executableName);

            if (File.Exists(candidate))
                return candidate;
        }

        return null;
    }
}
