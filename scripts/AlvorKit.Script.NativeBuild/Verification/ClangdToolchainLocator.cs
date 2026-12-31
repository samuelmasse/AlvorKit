namespace AlvorKit;

/// <summary>Locates host Clang compilers, pinned CoreCLR header trees, and Windows SDK include paths for <c>clangd</c>.</summary>
/// <param name="processRunner">Process runner used to query Visual Studio installation paths.</param>
internal class ClangdToolchainLocator(IProcessRunner processRunner)
{
    /// <summary>Resolves the pinned CoreCLR source root containing <c>cor.h</c> and <c>corprof.h</c>.</summary>
    public static string FindCoreClrSource(string repositoryRoot, string tag, string? environmentOverride)
    {
        var candidates = new List<string>();

        if (!string.IsNullOrWhiteSpace(environmentOverride))
            candidates.Add(environmentOverride);

        candidates.Add(Path.Combine(repositoryRoot, "out", "upstream", "dotnet-runtime"));
        candidates.Add(Path.Combine(repositoryRoot, "out", "upstream", $"dotnet-runtime-{tag}"));
        candidates.Add(Path.Combine(repositoryRoot, "out", "upstream", $"dotnet-runtime-git-{tag}"));

        foreach (var candidate in candidates)
        {
            var corHeader = Path.Combine(candidate, "src", "coreclr", "inc", "cor.h");
            var profilerHeader = Path.Combine(candidate, "src", "coreclr", "pal", "prebuilt", "inc", "corprof.h");

            if (File.Exists(corHeader) && File.Exists(profilerHeader))
                return Path.GetFullPath(candidate);
        }

        throw new InvalidOperationException(
            $"CoreCLR {tag} headers were not found. Set ALVORKIT_CORECLR_SOURCE or populate out/upstream/dotnet-runtime-{tag}.");
    }

    /// <summary>Locates standalone LLVM 23 <c>clang-cl.exe</c> on Windows or <c>clang++</c> on PATH.</summary>
    public async Task<string> FindClangDriverAsync(string workingDirectory)
    {
        if (OperatingSystem.IsWindows())
        {
            var standalone = FindStandaloneWindowsClangCl();

            if (standalone != null)
                return standalone;
        }

        var onPath = FindOnPath("clang-cl.exe");

        if (onPath != null)
            return onPath;

        if (OperatingSystem.IsWindows())
        {
            var fromVs = await FindWindowsClangClAsync(workingDirectory);

            if (fromVs != null)
                return fromVs;
        }

        var clangPlusPlus = FindOnPath("clang++");

        if (clangPlusPlus != null)
            return clangPlusPlus;

        throw new InvalidOperationException(
            "clangd metadata needs clang-cl or clang++. Install LLVM 23 or put clang++ on PATH.");
    }

    /// <summary>Resolves MSVC and Windows SDK include directories corresponding to <paramref name="compiler"/>.</summary>
    public static IReadOnlyList<string> FindWindowsSystemIncludes(string compiler)
    {
        string? msvcDir = null;
        const string llvmMarker = @"\VC\Tools\Llvm\";
        var markerIndex = compiler.IndexOf(llvmMarker, StringComparison.OrdinalIgnoreCase);

        if (markerIndex >= 0)
            msvcDir = FindLatestMsvcInclude(Path.Combine(compiler[..markerIndex], "VC", "Tools", "MSVC"));

        msvcDir ??= FindAnyMsvcInclude();

        if (msvcDir == null)
            throw new InvalidOperationException("No MSVC C++ headers were found in a Visual Studio installation.");

        var sdkRoot = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Windows Kits", "10", "Include");
        var sdkVersion = Directory.Exists(sdkRoot)
            ? Directory.EnumerateDirectories(sdkRoot).OrderByDescending(Path.GetFileName, StringComparer.OrdinalIgnoreCase).FirstOrDefault()
            : null;

        if (sdkVersion == null)
            throw new InvalidOperationException($"No Windows SDK headers were found under {sdkRoot}.");

        var msvcParent = Directory.GetParent(msvcDir)!.FullName;
        string[] candidates =
        [
            msvcDir,
            Path.Combine(msvcParent, "atlmfc", "include"),
            Path.Combine(sdkVersion, "ucrt"),
            Path.Combine(sdkVersion, "shared"),
            Path.Combine(sdkVersion, "um"),
            Path.Combine(sdkVersion, "winrt"),
            Path.Combine(sdkVersion, "cppwinrt"),
        ];

        return candidates.Where(Directory.Exists).ToArray();
    }

    private static string? FindStandaloneWindowsClangCl()
    {
        var llvmRoot = Environment.GetEnvironmentVariable(SysrootLayout.LlvmRootEnvironmentVariable);

        if (!string.IsNullOrWhiteSpace(llvmRoot))
        {
            var envCandidate = Path.Combine(llvmRoot.Trim(), "bin", "clang-cl.exe");

            if (File.Exists(envCandidate))
                return envCandidate;
        }

        var defaultCandidate = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "LLVM", "bin", "clang-cl.exe");
        return File.Exists(defaultCandidate) ? defaultCandidate : null;
    }

    private async Task<string?> FindWindowsClangClAsync(string workingDirectory)
    {
        var programFilesX86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        var vswhere = Path.Combine(programFilesX86, "Microsoft Visual Studio", "Installer", "vswhere.exe");

        if (File.Exists(vswhere))
        {
            string[] vswhereArgs =
            [
                "-products",
                "*",
                "-requires",
                "Microsoft.VisualStudio.Component.VC.Llvm.Clang",
                "-property",
                "installationPath",
            ];
            var output = await processRunner.CaptureAsync(new(vswhere, vswhereArgs, workingDirectory));

            foreach (var install in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
            {
                var candidate = Path.Combine(install.Trim(), "VC", "Tools", "Llvm", "x64", "bin", "clang-cl.exe");

                if (File.Exists(candidate))
                    return candidate;
            }
        }

        foreach (var root in VisualStudioRoots())
        {
            var found = Directory.EnumerateFiles(root, "clang-cl.exe", SearchOption.AllDirectories)
                .Where(path => path.Contains(@"VC\Tools\Llvm\x64\bin\", StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(path => path, StringComparer.OrdinalIgnoreCase)
                .FirstOrDefault();

            if (found != null)
                return found;
        }

        return null;
    }

    private static string? FindAnyMsvcInclude()
    {
        foreach (var root in VisualStudioRoots())
        {
            var found = Directory.EnumerateDirectories(root, "MSVC", SearchOption.AllDirectories)
                .Select(FindLatestMsvcInclude)
                .FirstOrDefault(dir => dir != null);

            if (found != null)
                return found;
        }

        return null;
    }

    private static IEnumerable<string> VisualStudioRoots()
    {
        string[] roots =
        [
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Microsoft Visual Studio"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Microsoft Visual Studio"),
        ];

        return roots.Where(Directory.Exists);
    }

    private static string? FindLatestMsvcInclude(string msvcRoot)
    {
        if (!Directory.Exists(msvcRoot))
            return null;

        return Directory.EnumerateDirectories(msvcRoot)
            .OrderByDescending(dir => dir, StringComparer.OrdinalIgnoreCase)
            .Select(dir => Path.Combine(dir, "include"))
            .FirstOrDefault(Directory.Exists);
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
