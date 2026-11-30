namespace AlvorKit;

/// <summary>Executes native build plans for one library and target RID.</summary>
/// <param name="library">Resolved library metadata and paths.</param>
/// <param name="target">Target runtime identifier to build.</param>
/// <param name="processRunner">External process runner.</param>
/// <param name="host">Host values used for compatibility checks.</param>
[ExcludeFromCodeCoverage]
internal class NativeBuildRunner(
    LibraryBuildContext library,
    TargetRid target,
    IProcessRunner processRunner,
    HostInfo host)
{
    /// <summary>Creates a runner with default side-effect services.</summary>
    public NativeBuildRunner(LibraryBuildContext library, TargetRid target)
        : this(library, target, new ProcessRunner(), HostInfo.Current()) { }

    /// <summary>Builds the target binary(s) and verifies platform dependencies.</summary>
    public async Task BuildAsync()
    {
        HostCompatibility.EnsureCanBuild(target, host);
        var platform = library.Build.Platform(target.OperatingSystem);
        Console.WriteLine($"Building {library.Name} {target.Value} ({library.NativeVersion})");
        await SourceArchiveFetcher.EnsureSourceAsync(library, processRunner);
        SourcePatcher.Apply(library);
        Directory.CreateDirectory(library.OutputDirectory(target));
        await BuildAsync(platform);
        await NativeBuildVerifier.VerifyAsync(library, target, processRunner, platform);

        foreach (var outputFile in library.OutputFiles(target, platform))
            Console.WriteLine($"OK {outputFile}");
    }

    /// <summary>Dispatches the manifest build kind to the matching build strategy.</summary>
    private Task BuildAsync(PlatformBuildConfig platform) =>
        library.Build.Kind switch
        {
            "single-c" => BuildSingleCAsync(platform),
            "cmake" => BuildCMakeAsync(platform),
            "moltenvk" => BuildMoltenVkAsync(),
            _ => throw new InvalidOperationException($"{library.Name}: unknown native build kind '{library.Build.Kind}'."),
        };

    /// <summary>Runs a direct compiler build for the selected platform.</summary>
    private async Task BuildSingleCAsync(PlatformBuildConfig platform)
    {
        if (target.OperatingSystem == TargetOperatingSystem.Windows)
        {
            await WindowsScriptRunner.RunAsync(processRunner, WindowsBuildScripts.SingleC(library, target, platform));
            return;
        }

        var commands = target.OperatingSystem == TargetOperatingSystem.Linux
            ? NativeBuildPlanner.LinuxInstallCommands(target, platform).Concat(NativeBuildPlanner.SingleCLinuxCommands(library, target, platform))
            : NativeBuildPlanner.SingleCMacCommands(library, target, platform);

        foreach (var command in commands)
            await processRunner.RunAsync(command);
    }

    /// <summary>Runs a CMake build for the selected platform and stages all configured outputs.</summary>
    private async Task BuildCMakeAsync(PlatformBuildConfig platform)
    {
        if (target.OperatingSystem == TargetOperatingSystem.Windows)
        {
            await WindowsScriptRunner.RunAsync(processRunner, WindowsBuildScripts.CMake(library, target, platform));
            return;
        }

        var installCommands = target.OperatingSystem == TargetOperatingSystem.Linux
            ? NativeBuildPlanner.LinuxInstallCommands(target, platform)
            : [];
        var buildCommands = target.OperatingSystem == TargetOperatingSystem.Linux
            ? NativeBuildPlanner.CMakeLinuxCommands(library, target, platform)
            : NativeBuildPlanner.CMakeMacCommands(library, target, platform);

        foreach (var command in installCommands.Concat(buildCommands.Take(2)))
            await processRunner.RunAsync(command);

        CopyCMakeOutputs(platform);

        foreach (var postCommand in buildCommands.Skip(2))
            await processRunner.RunAsync(postCommand);
    }

    /// <summary>Runs the macOS MoltenVK fetch, build, lipo-thin, install-name, and strip pipeline.</summary>
    private async Task BuildMoltenVkAsync()
    {
        var universalDylib = Path.Combine([library.SourceDirectory, .. NativeBuildPlanner.MoltenVkUniversalDylibRelativePath.Split('/')]);
        var commands = NativeBuildPlanner.MoltenVkMacCommands(library, target);
        var effectiveCommands = File.Exists(universalDylib) ? commands.Skip(2) : commands;

        foreach (var command in effectiveCommands)
            await processRunner.RunAsync(command);
    }

    /// <summary>Copies all resolved CMake outputs into the package runtimes directory.</summary>
    private void CopyCMakeOutputs(PlatformBuildConfig platform)
    {
        var cmakeOutputs = NativeBuildPlanner.RequiredCMakeOutputs(library, platform);
        var stagedOutputs = library.OutputFiles(target, platform);

        for (var i = 0; i < cmakeOutputs.Count; i++)
            File.Copy(ResolveFile(library.BuildFile(target, cmakeOutputs[i])), stagedOutputs[i], overwrite: true);
    }

    /// <summary>Returns the final linked target when the file is a link, otherwise the original path.</summary>
    private static string ResolveFile(string path)
    {
        var info = new FileInfo(path);
        return info.ResolveLinkTarget(returnFinalTarget: true)?.FullName ?? path;
    }
}
