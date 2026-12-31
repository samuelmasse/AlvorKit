namespace AlvorKit;

/// <summary>Runs platform-specific or cross-host LLVM checks against every staged native binary.</summary>
internal static class NativeBuildVerifier
{
    private static readonly RepositoryTemplateSet WindowsTemplates =
        RepositoryTemplates.ForArea(typeof(NativeBuildVerifier), "native-build/windows");

    /// <summary>Runs native-host dependency verification for every staged output file.</summary>
    public static Task VerifyAsync(
        LibraryBuildContext library,
        TargetRid target,
        IProcessRunner processRunner,
        PlatformBuildConfig platform) =>
        VerifyAsync(library, target, processRunner, platform, isCrossBuild: false);

    /// <summary>Runs dependency and architecture verification for every staged output file.</summary>
    public static async Task VerifyAsync(
        LibraryBuildContext library,
        TargetRid target,
        IProcessRunner processRunner,
        PlatformBuildConfig platform,
        bool isCrossBuild)
    {
        foreach (var outputFile in library.OutputFiles(target, platform))
        {
            if (isCrossBuild)
                await VerifyCrossAsync(outputFile, target, processRunner, platform);
            else if (target.OperatingSystem == TargetOperatingSystem.Windows)
                await WindowsScriptRunner.RunAsync(processRunner, WindowsVerifyScript(outputFile, target));
            else if (target.OperatingSystem == TargetOperatingSystem.Linux)
                await VerifyLinuxAsync(outputFile, target, processRunner, platform);
            else await VerifyMacAsync(outputFile, target, processRunner);
        }
    }

    /// <summary>Generates Windows import-library verification script for the primary library output.</summary>
    internal static string WindowsVerifyScript(LibraryBuildContext library, TargetRid target) =>
        WindowsVerifyScript(library.OutputFile(target), target);

    /// <summary>Generates Windows import-library verification script for one binary path.</summary>
    internal static string WindowsVerifyScript(string outputFile, TargetRid target) =>
        WindowsTemplates.Render(
            "verify.ps1.tmpl",
            ("VisualStudioDevShell", WindowsBuildScripts.VisualStudioDevShell(target)),
            ("OutputFile", CommandText.PowerShellQuote(outputFile)));

    private static Task VerifyCrossAsync(
        string outputFile,
        TargetRid target,
        IProcessRunner processRunner,
        PlatformBuildConfig platform) => target.OperatingSystem switch
    {
        TargetOperatingSystem.Windows => VerifyCrossWindowsAsync(outputFile, processRunner),
        TargetOperatingSystem.Linux => VerifyCrossLinuxAsync(outputFile, processRunner, platform),
        TargetOperatingSystem.MacOS => VerifyCrossMacAsync(outputFile, target, processRunner),
        _ => throw new PlatformNotSupportedException(),
    };

    private static async Task VerifyCrossWindowsAsync(string outputFile, IProcessRunner processRunner)
    {
        var readObj = SysrootLayout.ResolveLlvmTool("llvm-readobj");
        var output = await processRunner.CaptureAsync(new(readObj, ["--coff-imports", outputFile]));
        var dependencies = NativeDependencyVerifier.PeDependencies(output);
        Console.WriteLine($"PE imports for {outputFile}:");

        foreach (var dependency in dependencies)
            Console.WriteLine("  " + dependency);

        NativeDependencyVerifier.EnsureStaticWindowsCrt(dependencies);
    }

    private static async Task VerifyCrossLinuxAsync(
        string outputFile,
        IProcessRunner processRunner,
        PlatformBuildConfig platform)
    {
        var readObj = SysrootLayout.ResolveLlvmTool("llvm-readobj");
        var output = await processRunner.CaptureAsync(new(readObj, ["--elf-output-style=GNU", "-d", outputFile]));
        var dependencies = NativeDependencyVerifier.ElfDependencies(output);
        Console.WriteLine($"ELF dependencies for {outputFile}:");

        foreach (var dependency in dependencies)
            Console.WriteLine("  " + dependency);

        NativeDependencyVerifier.EnsureElfDependenciesAllowed(dependencies, platform.AllowedDependencies);
    }

    private static async Task VerifyCrossMacAsync(string outputFile, TargetRid target, IProcessRunner processRunner)
    {
        var readObj = SysrootLayout.ResolveLlvmTool("llvm-readobj");
        var headers = await processRunner.CaptureAsync(new(readObj, ["--file-headers", outputFile]));

        if (!NativeDependencyVerifier.MachOArchitectureMatches(headers, target))
            throw new InvalidOperationException($"{outputFile} does not match {target.MacArchitecture}.");

        var objDump = SysrootLayout.ResolveLlvmTool("llvm-objdump");
        var privateHeaders = await processRunner.CaptureAsync(new(objDump, ["--macho", "--private-headers", outputFile]));
        NativeDependencyVerifier.EnsureValidMachO(privateHeaders, outputFile, target);
        var installName = NativeDependencyVerifier.MachOInstallName(privateHeaders);

        if (!string.IsNullOrEmpty(installName))
            Console.WriteLine($"Mach-O install name for {outputFile}: {installName}");

        Console.WriteLine($"Mach-O dependencies for {outputFile}:");

        foreach (var dependency in NativeDependencyVerifier.MachOLoadDylibs(privateHeaders))
            Console.WriteLine("  " + dependency);
    }

    private static async Task VerifyLinuxAsync(
        string outputFile,
        TargetRid target,
        IProcessRunner processRunner,
        PlatformBuildConfig platform)
    {
        var output = await processRunner.CaptureAsync(new(target.LinuxReadElf, ["-d", outputFile]));
        var dependencies = NativeDependencyVerifier.ElfDependencies(output);
        Console.WriteLine($"ELF dependencies for {outputFile}:");

        foreach (var dependency in dependencies)
            Console.WriteLine("  " + dependency);

        NativeDependencyVerifier.EnsureElfDependenciesAllowed(dependencies, platform.AllowedDependencies);
    }

    private static async Task VerifyMacAsync(string outputFile, TargetRid target, IProcessRunner processRunner)
    {
        var fileOutput = await processRunner.CaptureAsync(new("file", [outputFile]));
        Console.Write(fileOutput);

        if (!fileOutput.Contains(target.MacArchitecture, StringComparison.Ordinal))
            throw new InvalidOperationException($"{outputFile} is not {target.MacArchitecture}.");

        Console.Write(await processRunner.CaptureAsync(new("otool", ["-L", outputFile])));
    }
}
