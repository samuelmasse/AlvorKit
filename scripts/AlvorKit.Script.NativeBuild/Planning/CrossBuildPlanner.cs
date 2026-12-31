namespace AlvorKit;

/// <summary>Plans cross-compilation CMake commands using LLVM 23 toolchain files under <c>native/cmake/toolchains/</c>.</summary>
internal static class CrossBuildPlanner
{
    /// <summary>Plans configure, build, and optional strip commands for a cross-compiled desktop RID.</summary>
    public static IReadOnlyList<CommandSpec> CMakeCommands(
        LibraryBuildContext library,
        TargetRid target,
        PlatformBuildConfig platform,
        string sysrootsRoot)
    {
        var cmakeExe = SysrootLayout.ResolveCMakeExecutable();
        var toolchainFile = SysrootLayout.ToolchainFile(library.RepositoryRoot, target);
        var env = new Dictionary<string, string>(platform.EnvironmentFor(target), StringComparer.Ordinal)
        {
            [SysrootLayout.EnvironmentVariable] = sysrootsRoot,
        };
        List<string> configureArgs =
        [
            "--fresh", "-S", library.SourceDirectory, "-B", library.BuildDirectory(target),
            "-G", "Ninja",
            "-DCMAKE_TOOLCHAIN_FILE=" + toolchainFile,
            "-DLLVM_SYSROOTS_DIR=" + sysrootsRoot,
            "-DCMAKE_BUILD_TYPE=Release",
        ];

        if (target.OperatingSystem == TargetOperatingSystem.Windows)
        {
            configureArgs.Add("-DCMAKE_POLICY_DEFAULT_CMP0091=NEW");
            configureArgs.Add("-DCMAKE_MSVC_RUNTIME_LIBRARY=MultiThreaded");
        }
        else if (target.OperatingSystem == TargetOperatingSystem.MacOS)
        {
            var deploymentTarget = platform.MacDeploymentTarget ?? "13.0";
            configureArgs.Add("-DCMAKE_OSX_DEPLOYMENT_TARGET=" + deploymentTarget);
        }

        foreach (var option in platform.CMakeOptionsFor(target))
        {
            if (option.StartsWith("-DCMAKE_C_COMPILER=", StringComparison.OrdinalIgnoreCase)
                || option.StartsWith("-DCMAKE_CXX_COMPILER=", StringComparison.OrdinalIgnoreCase))
                continue;

            configureArgs.Add(option);
        }

        var commands = new List<CommandSpec>
        {
            new(cmakeExe, configureArgs, Environment: env),
            new(cmakeExe, NativeBuildPlanner.BuildCMakeBuildArgs(library.BuildDirectory(target), platform), Environment: env),
        };

        if (target.OperatingSystem != TargetOperatingSystem.Windows)
        {
            var stripExe = SysrootLayout.ResolveLlvmTool("llvm-strip");

            foreach (var outputFile in library.OutputFiles(target, platform))
            {
                string[] stripArgs = target.OperatingSystem == TargetOperatingSystem.MacOS
                    ? ["-x", outputFile]
                    : [outputFile];
                commands.Add(new(stripExe, stripArgs));
            }
        }

        return commands;
    }
}
