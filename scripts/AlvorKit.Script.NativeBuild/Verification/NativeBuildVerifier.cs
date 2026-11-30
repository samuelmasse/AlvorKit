namespace AlvorKit;

/// <summary>Runs platform-specific checks against every staged native binary.</summary>
internal static class NativeBuildVerifier
{
    /// <summary>Template files for Windows native build verification scripts.</summary>
    private static readonly RepositoryTemplateSet WindowsTemplates =
        RepositoryTemplates.ForArea(typeof(NativeBuildVerifier), "native-build/windows");

    /// <summary>Runs dependency verification for every staged output file on the target platform.</summary>
    public static async Task VerifyAsync(
        LibraryBuildContext library,
        TargetRid target,
        IProcessRunner processRunner,
        PlatformBuildConfig platform)
    {
        foreach (var outputFile in library.OutputFiles(target, platform))
        {
            if (target.OperatingSystem == TargetOperatingSystem.Windows)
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

    /// <summary>Verifies Linux ELF dependencies against the manifest allow-list.</summary>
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

    /// <summary>Verifies the macOS binary architecture and prints linked libraries.</summary>
    private static async Task VerifyMacAsync(string outputFile, TargetRid target, IProcessRunner processRunner)
    {
        var fileOutput = await processRunner.CaptureAsync(new("file", [outputFile]));
        Console.Write(fileOutput);

        if (!fileOutput.Contains(target.MacArchitecture, StringComparison.Ordinal))
            throw new InvalidOperationException($"{outputFile} is not {target.MacArchitecture}.");

        Console.Write(await processRunner.CaptureAsync(new("otool", ["-L", outputFile])));
    }
}
