namespace AlvorKit;

/// <summary>Resolves shared LLVM 23 tools and <c>LLVM_SYSROOTS_DIR</c> cross-compilation paths.</summary>
internal static class SysrootLayout
{
    /// <summary>Environment variable overriding the shared machine-local sysroot directory.</summary>
    public const string EnvironmentVariable = "LLVM_SYSROOTS_DIR";

    /// <summary>Environment variable overriding the LLVM 23 installation root.</summary>
    public const string LlvmRootEnvironmentVariable = "LLVM_ROOT";

    /// <summary>Default private GitHub repository hosting versioned sysroot releases.</summary>
    public const string DefaultRepository = "samuelmasse/llvm-sysroots";

    /// <summary>Resolves the active sysroots directory from <c>LLVM_SYSROOTS_DIR</c> or the host default cache.</summary>
    public static string ResolveDefaultRoot()
    {
        var configured = Environment.GetEnvironmentVariable(EnvironmentVariable);

        if (!string.IsNullOrWhiteSpace(configured))
            return Path.GetFullPath(configured.Trim());

        if (OperatingSystem.IsWindows())
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "llvm-sysroots");

        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".cache", "llvm-sysroots");
    }

    /// <summary>Returns true when <paramref name="target"/> is one of the 4 LLVM cross-compilable desktop RIDs.</summary>
    public static bool IsCrossDesktopRid(TargetRid target) =>
        target.Value is "win-x64" or "linux-x64" or "osx-arm64" or "osx-x64";

    /// <summary>Returns the sysroot subdirectory name for a cross-compilable desktop target.</summary>
    public static string SubdirectoryName(TargetRid target) => target.OperatingSystem switch
    {
        TargetOperatingSystem.Windows when target.Architecture == TargetArchitecture.X64 => "win-x64",
        TargetOperatingSystem.Linux when target.Architecture == TargetArchitecture.X64 => "linux-x64",
        TargetOperatingSystem.MacOS when target.Architecture is TargetArchitecture.Arm64 or TargetArchitecture.X64 => "macos",
        _ => throw new PlatformNotSupportedException($"{target.Value} does not have an LLVM cross-sysroot layout."),
    };

    /// <summary>Returns the expected sentinel file path used to verify a target sysroot is populated.</summary>
    public static string SentinelPath(string sysrootsRoot, TargetRid target) => target.OperatingSystem switch
    {
        TargetOperatingSystem.Windows => Path.Combine(sysrootsRoot, "win-x64", "sdk", "include", "ucrt", "stdlib.h"),
        TargetOperatingSystem.Linux => Path.Combine(sysrootsRoot, "linux-x64", "usr", "include", "stdlib.h"),
        TargetOperatingSystem.MacOS => Path.Combine(sysrootsRoot, "macos", "MacOSX.sdk", "usr", "include", "stdlib.h"),
        _ => throw new PlatformNotSupportedException($"{target.Value} is not supported."),
    };

    /// <summary>Returns true when <paramref name="sysrootsRoot"/> contains a populated sysroot for <paramref name="target"/>.</summary>
    public static bool HasSysroot(string? sysrootsRoot, TargetRid target)
    {
        if (string.IsNullOrWhiteSpace(sysrootsRoot) || !IsCrossDesktopRid(target))
            return false;

        return File.Exists(SentinelPath(sysrootsRoot, target));
    }

    /// <summary>Returns the checked-in CMake toolchain file path for <paramref name="target"/>.</summary>
    public static string ToolchainFile(string repositoryRoot, TargetRid target) =>
        Path.Combine(repositoryRoot, "native", "cmake", "toolchains", $"llvm-{target.Value}.cmake");

    /// <summary>Locates an LLVM executable from <c>LLVM_ROOT</c>, standard install paths, or <c>PATH</c>.</summary>
    public static string ResolveLlvmTool(string toolName)
    {
        var fileName = OperatingSystem.IsWindows() && !toolName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
            ? toolName + ".exe"
            : toolName;

        var llvmRoot = Environment.GetEnvironmentVariable(LlvmRootEnvironmentVariable);

        if (!string.IsNullOrWhiteSpace(llvmRoot))
        {
            var envCandidate = Path.Combine(llvmRoot.Trim(), "bin", fileName);

            if (File.Exists(envCandidate))
                return envCandidate;
        }

        if (OperatingSystem.IsWindows())
        {
            var defaultCandidate = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "LLVM", "bin", fileName);

            if (File.Exists(defaultCandidate))
                return defaultCandidate;
        }

        var onPath = FindOnPath(fileName);

        return onPath ?? toolName;
    }

    /// <summary>Locates <c>cmake</c> from <c>PATH</c> or Visual Studio BuildTools on Windows.</summary>
    public static string ResolveCMakeExecutable()
    {
        var fileName = OperatingSystem.IsWindows() ? "cmake.exe" : "cmake";
        var onPath = FindOnPath(fileName);

        if (onPath != null)
            return onPath;

        if (!OperatingSystem.IsWindows())
            return "cmake";

        var programFilesX86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        var vsRoot = Path.Combine(programFilesX86, "Microsoft Visual Studio");

        if (!Directory.Exists(vsRoot))
            return "cmake";

        var found = Directory.EnumerateFiles(vsRoot, "cmake.exe", SearchOption.AllDirectories)
            .OrderByDescending(static path => path, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault();

        return found ?? "cmake";
    }

    /// <summary>Returns the default sync target set for the supplied host operating system.</summary>
    public static IReadOnlyList<string> DefaultTargetsForHost(HostInfo host) =>
        host.IsWindows ? ["linux-x64", "macos"] : ["win-x64", "linux-x64", "macos"];

    private static string? FindOnPath(string fileName)
    {
        var pathVar = Environment.GetEnvironmentVariable("PATH");

        if (string.IsNullOrWhiteSpace(pathVar))
            return null;

        foreach (var segment in pathVar.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            var candidate = Path.Combine(segment.Trim(), fileName);

            if (File.Exists(candidate))
                return candidate;
        }

        return null;
    }
}
