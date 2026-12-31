namespace AlvorKit;

/// <summary>Creates side-effect-free command specs and scripts for native builds.</summary>
internal static class NativeBuildPlanner
{
    /// <summary>Relative path inside a MoltenVK checkout where <c>make macos</c> writes the universal dylib.</summary>
    internal const string MoltenVkUniversalDylibRelativePath = "Package/Latest/MoltenVK/dynamic/dylib/macOS/libMoltenVK.dylib";

    /// <summary>Plans Linux package installation commands.</summary>
    public static IReadOnlyList<CommandSpec> LinuxInstallCommands(TargetRid target, PlatformBuildConfig platform)
    {
        var packages = platform.LinuxPackages(target).ToArray();

        if (packages.Length == 0)
            return [];

        var addArchitecture = target.Architecture == TargetArchitecture.Arm && platform.ArmArchitecture is { Length: > 0 }
            ? [new CommandSpec("sudo", ["dpkg", "--add-architecture", platform.ArmArchitecture])]
            : Array.Empty<CommandSpec>();

        return
        [
            .. addArchitecture,
            new("sudo", ["apt-get", "update", "-qq"]),
            new("sudo", ["apt-get", "install", "-y", "-qq", .. packages]),
        ];
    }

    /// <summary>Plans commands for a direct Linux C compiler build.</summary>
    public static IReadOnlyList<CommandSpec> SingleCLinuxCommands(
        LibraryBuildContext library,
        TargetRid target,
        PlatformBuildConfig platform)
    {
        var implFile = RequiredImplFile(library);
        return
        [
            new(target.LinuxCompiler, [
                "-shared", "-fPIC", "-O2", "-Wl,--no-undefined",
                "-I", library.SourceDirectory,
                "-o", library.OutputFile(target),
                implFile,
                .. platform.LinkLibraries.Select(link => "-l" + link),
            ], library.BuildDirectory(target), CreateWorkingDirectory: true),
            new(target.LinuxStrip, [library.OutputFile(target)]),
        ];
    }

    /// <summary>Plans commands for a direct macOS clang build.</summary>
    public static IReadOnlyList<CommandSpec> SingleCMacCommands(
        LibraryBuildContext library,
        TargetRid target,
        PlatformBuildConfig platform)
    {
        var outputFile = library.OutputFile(target);
        var minVersion = platform.MacDeploymentTarget ?? "11.0";
        return
        [
            new("clang", [
                "-dynamiclib", "-O2", "-arch", target.MacArchitecture,
                "-mmacosx-version-min=" + minVersion,
                "-install_name", "@rpath/" + Path.GetFileName(outputFile),
                "-I", library.SourceDirectory,
                "-o", outputFile,
                RequiredImplFile(library),
                .. platform.LinkLibraries.Select(link => "-l" + link),
            ], library.BuildDirectory(target), CreateWorkingDirectory: true),
            new("strip", ["-x", outputFile]),
        ];
    }

    /// <summary>Plans commands for a Linux CMake build (configure, build, and strip for every output).</summary>
    public static IReadOnlyList<CommandSpec> CMakeLinuxCommands(
        LibraryBuildContext library,
        TargetRid target,
        PlatformBuildConfig platform)
    {
        var env = platform.EnvironmentFor(target);
        List<string> configureArgs = ["--fresh", "-S", library.SourceDirectory, "-B", library.BuildDirectory(target)];

        if (!string.IsNullOrWhiteSpace(platform.CMakeGenerator))
            configureArgs.AddRange(["-G", platform.CMakeGenerator]);

        configureArgs.AddRange([
            "-DCMAKE_C_COMPILER=" + target.LinuxCompiler,
            "-DCMAKE_CXX_COMPILER=" + target.LinuxCxxCompiler,
            "-DCMAKE_BUILD_TYPE=Release",
        ]);
        configureArgs.AddRange(platform.CMakeOptionsFor(target));

        var commands = new List<CommandSpec>
        {
            new("cmake", configureArgs, Environment: env),
            new("cmake", BuildCMakeBuildArgs(library.BuildDirectory(target), platform), Environment: env),
        };

        foreach (var outputFile in library.OutputFiles(target, platform))
            commands.Add(new(target.LinuxStrip, [outputFile]));

        return commands;
    }

    /// <summary>Plans commands for a macOS CMake build (configure, build, optional install_name_tool, and strip).</summary>
    public static IReadOnlyList<CommandSpec> CMakeMacCommands(
        LibraryBuildContext library,
        TargetRid target,
        PlatformBuildConfig platform)
    {
        var env = platform.EnvironmentFor(target);
        var deploymentTarget = platform.MacDeploymentTarget ?? "11.0";
        List<string> configureArgs = ["--fresh", "-S", library.SourceDirectory, "-B", library.BuildDirectory(target)];

        if (!string.IsNullOrWhiteSpace(platform.CMakeGenerator))
            configureArgs.AddRange(["-G", platform.CMakeGenerator]);

        configureArgs.AddRange([
            "-DCMAKE_BUILD_TYPE=Release",
            "-DCMAKE_OSX_ARCHITECTURES=" + target.MacArchitecture,
            "-DCMAKE_OSX_DEPLOYMENT_TARGET=" + deploymentTarget,
        ]);
        configureArgs.AddRange(platform.CMakeOptionsFor(target));

        var commands = new List<CommandSpec>
        {
            new("cmake", configureArgs, Environment: env),
            new("cmake", BuildCMakeBuildArgs(library.BuildDirectory(target), platform), Environment: env),
        };

        foreach (var outputFile in library.OutputFiles(target, platform))
        {
            if (platform.CMakeOutputs.Length > 0)
                commands.Add(new("install_name_tool", ["-id", "@rpath/" + Path.GetFileName(outputFile), outputFile]));

            commands.Add(new("strip", ["-x", outputFile]));

            if (platform.CMakeOutputs.Length > 0)
                commands.Add(new("codesign", ["--force", "--sign", "-", outputFile]));
        }

        return commands;
    }

    /// <summary>Plans cross-compilation CMake commands using a checked-in LLVM 23 toolchain file.</summary>
    public static IReadOnlyList<CommandSpec> CMakeCrossCommands(
        LibraryBuildContext library,
        TargetRid target,
        PlatformBuildConfig platform,
        string sysrootsRoot) =>
        CrossBuildPlanner.CMakeCommands(library, target, platform, sysrootsRoot);

    /// <summary>Plans commands to fetch dependencies, build MoltenVK for macOS, and thin it to <paramref name="target"/>.</summary>
    public static IReadOnlyList<CommandSpec> MoltenVkMacCommands(LibraryBuildContext library, TargetRid target)
    {
        if (target.OperatingSystem != TargetOperatingSystem.MacOS)
            throw new PlatformNotSupportedException($"MoltenVK is macOS-only and cannot build for {target.Value}.");

        var universalDylib = Path.Combine([library.SourceDirectory, .. MoltenVkUniversalDylibRelativePath.Split('/')]);
        var outputFile = library.OutputFile(target);
        var fetchScript = Path.Combine(library.SourceDirectory, "fetchDependencies");
        return
        [
            new("/bin/bash", [fetchScript, "--macos"], library.SourceDirectory),
            new("make", ["macos"], library.SourceDirectory),
            new("lipo", ["-thin", target.MacArchitecture, universalDylib, "-output", outputFile]),
            new("install_name_tool", ["-id", "@rpath/" + Path.GetFileName(outputFile), outputFile]),
            new("strip", ["-x", outputFile]),
            new("codesign", ["--force", "--sign", "-", outputFile]),
        ];
    }

    /// <summary>Returns the local implementation file required by single-C builds.</summary>
    public static string RequiredImplFile(LibraryBuildContext library) =>
        library.Metadata.ImplFile is { Length: > 0 } implFile
            ? Path.Combine(library.LibraryDirectory, implFile)
            : throw new InvalidOperationException($"{library.Name}: single-c builds require implFile in conf/bindgen.yml.");

    /// <summary>Returns the single configured CMake output or throws a manifest error.</summary>
    public static string RequiredCMakeOutput(LibraryBuildContext library, PlatformBuildConfig platform) =>
        platform.CMakeOutput is { Length: > 0 } output
            ? library.ReplaceVersionTokens(output)
            : throw new InvalidOperationException($"{library.Name}: cmake builds require cmakeOutput.");

    /// <summary>Returns all configured CMake outputs (supporting both <c>cmakeOutputs</c> and <c>cmakeOutput</c>).</summary>
    public static IReadOnlyList<string> RequiredCMakeOutputs(LibraryBuildContext library, PlatformBuildConfig platform)
    {
        if (platform.CMakeOutputs.Length > 0)
            return platform.CMakeOutputs.Select(library.ReplaceVersionTokens).ToArray();

        return [RequiredCMakeOutput(library, platform)];
    }

    /// <summary>Builds <c>cmake --build</c> arguments with parallel jobs and optional explicit targets.</summary>
    internal static IReadOnlyList<string> BuildCMakeBuildArgs(string buildDirectory, PlatformBuildConfig platform)
    {
        List<string> args = ["--build", buildDirectory, "-j"];

        if (platform.CMakeTargets.Length > 0)
        {
            args.Add("--target");
            args.AddRange(platform.CMakeTargets);
        }

        return args;
    }
}
