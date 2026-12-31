namespace AlvorKit;

/// <summary>Executes native build plans for one library and target RID.</summary>
/// <param name="library">Resolved library metadata and paths.</param>
/// <param name="target">Target runtime identifier to build.</param>
/// <param name="processRunner">External process runner.</param>
/// <param name="host">Host values used for compatibility checks.</param>
/// <param name="sysrootsRoot">Optional shared LLVM cross-compilation sysroots directory.</param>
[ExcludeFromCodeCoverage]
internal class NativeBuildRunner(
    LibraryBuildContext library,
    TargetRid target,
    IProcessRunner processRunner,
    HostInfo host,
    string? sysrootsRoot)
{
    /// <summary>Creates a runner with default side-effect services and host sysroot discovery.</summary>
    public NativeBuildRunner(LibraryBuildContext library, TargetRid target)
        : this(library, target, new ProcessRunner(), HostInfo.Current(), SysrootLayout.ResolveDefaultRoot()) { }

    /// <summary>Creates a runner with injected services and no cross-compilation sysroots.</summary>
    public NativeBuildRunner(LibraryBuildContext library, TargetRid target, IProcessRunner processRunner, HostInfo host)
        : this(library, target, processRunner, host, null) { }

    /// <summary>Builds the target binary(s) and verifies platform dependencies.</summary>
    public async Task BuildAsync()
    {
        HostCompatibility.EnsureCanBuild(target, host, sysrootsRoot, library.Build.Kind);
        var isCrossBuild = HostCompatibility.ShouldUseCrossToolchain(target, host, sysrootsRoot, library.Build.Kind);
        var platform = library.Build.Platform(target.OperatingSystem);
        Console.WriteLine($"Building {library.Name} {target.Value} ({library.NativeVersion}{(isCrossBuild ? ", cross" : "")})");
        await SourceArchiveFetcher.EnsureSourceAsync(library, processRunner);
        SourcePatcher.Apply(library);
        Directory.CreateDirectory(library.OutputDirectory(target));
        await BuildAsync(platform, isCrossBuild);
        await NativeBuildVerifier.VerifyAsync(library, target, processRunner, platform, isCrossBuild);

        foreach (var outputFile in library.OutputFiles(target, platform))
            Console.WriteLine($"OK {outputFile}");
    }

    private Task BuildAsync(PlatformBuildConfig platform, bool isCrossBuild) => library.Build.Kind switch
    {
        "single-c" => BuildSingleCAsync(platform),
        "cmake" => BuildCMakeAsync(platform, isCrossBuild),
        "moltenvk" => BuildMoltenVkAsync(),
        _ => throw new InvalidOperationException($"{library.Name}: unknown native build kind '{library.Build.Kind}'."),
    };

    private async Task BuildSingleCAsync(PlatformBuildConfig platform)
    {
        if (target.OperatingSystem == TargetOperatingSystem.Windows)
        {
            await WindowsScriptRunner.RunAsync(processRunner, WindowsBuildScripts.SingleC(library, target, platform));
            return;
        }

        var commands = target.OperatingSystem == TargetOperatingSystem.Linux
            ? NativeBuildPlanner.LinuxInstallCommands(target, platform)
                .Concat(NativeBuildPlanner.SingleCLinuxCommands(library, target, platform))
            : NativeBuildPlanner.SingleCMacCommands(library, target, platform);

        foreach (var command in commands)
            await processRunner.RunAsync(command);
    }

    private async Task BuildCMakeAsync(PlatformBuildConfig platform, bool isCrossBuild)
    {
        CleanStaleFetchContentSubbuilds(library.BuildDirectory(target));

        if (isCrossBuild)
        {
            var crossCommands = NativeBuildPlanner.CMakeCrossCommands(library, target, platform, sysrootsRoot!);

            foreach (var command in crossCommands.Take(2))
                await processRunner.RunAsync(command);

            CopyCMakeOutputs(platform);

            foreach (var postCommand in crossCommands.Skip(2))
                await processRunner.RunAsync(postCommand);

            return;
        }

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

    private async Task BuildMoltenVkAsync()
    {
        var universalDylib = Path.Combine([library.SourceDirectory, .. NativeBuildPlanner.MoltenVkUniversalDylibRelativePath.Split('/')]);
        var commands = NativeBuildPlanner.MoltenVkMacCommands(library, target);
        var effectiveCommands = File.Exists(universalDylib) ? commands.Skip(2) : commands;

        foreach (var command in effectiveCommands)
            await processRunner.RunAsync(command);
    }

    private void CopyCMakeOutputs(PlatformBuildConfig platform)
    {
        var cmakeOutputs = NativeBuildPlanner.RequiredCMakeOutputs(library, platform);
        var stagedOutputs = library.OutputFiles(target, platform);

        for (var i = 0; i < cmakeOutputs.Count; i++)
            File.Copy(ResolveFile(library.BuildFile(target, cmakeOutputs[i])), stagedOutputs[i], overwrite: true);
    }

    private static void CleanStaleFetchContentSubbuilds(string buildDirectory)
    {
        var depsDir = Path.Combine(buildDirectory, "_deps");

        if (!Directory.Exists(depsDir))
            return;

        foreach (var subbuild in Directory.EnumerateDirectories(depsDir, "*-subbuild"))
            Directory.Delete(subbuild, recursive: true);
    }

    private static string ResolveFile(string path)
    {
        var info = new FileInfo(path);
        return info.ResolveLinkTarget(returnFinalTarget: true)?.FullName ?? path;
    }
}
