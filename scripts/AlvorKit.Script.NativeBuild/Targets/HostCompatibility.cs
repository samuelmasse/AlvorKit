namespace AlvorKit;

/// <summary>Validates whether a target RID can be built natively or via LLVM cross-sysroots on a host.</summary>
internal static class HostCompatibility
{
    /// <summary>Throws when the requested target cannot be built natively by the supplied host.</summary>
    public static void EnsureCanBuild(TargetRid target, HostInfo host) =>
        EnsureCanBuild(target, host, null, null);

    /// <summary>Throws when the target cannot be built natively or via configured LLVM cross-sysroots.</summary>
    public static void EnsureCanBuild(TargetRid target, HostInfo host, string? sysrootsRoot, string? buildKind)
    {
        if (string.Equals(buildKind, "moltenvk", StringComparison.OrdinalIgnoreCase))
        {
            if (!host.IsMacOS)
                throw new PlatformNotSupportedException($"{target.Value} (moltenvk) must be built on macOS.");

            return;
        }

        if (IsNativeHostMatch(target, host))
            return;

        if (CanCrossBuild(target, host, sysrootsRoot, buildKind))
            return;

        if (IsCrossHost(host) && SysrootLayout.IsCrossDesktopRid(target) && buildKind != "single-c")
        {
            var subdir = SysrootLayout.SubdirectoryName(target);
            throw new PlatformNotSupportedException(
                $"{target.Value} cross-build on this host requires sysroot '{subdir}' under {SysrootLayout.EnvironmentVariable} "
                + "(run 'sysroots sync' or build on a native host).");
        }

        throw NativeRequirementException(target, host);
    }

    /// <summary>Returns true when <paramref name="host"/> matches <paramref name="target"/> natively.</summary>
    public static bool IsNativeHostMatch(TargetRid target, HostInfo host)
    {
        if (target.OperatingSystem == TargetOperatingSystem.Windows)
            return host.IsWindows;

        if (target.OperatingSystem == TargetOperatingSystem.MacOS)
            return host.IsMacOS;

        if (!host.IsLinux)
            return false;

        if (target.Architecture == TargetArchitecture.Arm)
            return true;

        var expected = target.Architecture == TargetArchitecture.X64 ? Architecture.X64 : Architecture.Arm64;
        return host.Architecture == expected;
    }

    /// <summary>Returns true when the build should execute through an LLVM cross-compilation toolchain file.</summary>
    public static bool ShouldUseCrossToolchain(TargetRid target, HostInfo host, string? sysrootsRoot, string? buildKind) =>
        !IsNativeHostMatch(target, host) && CanCrossBuild(target, host, sysrootsRoot, buildKind);

    private static bool CanCrossBuild(TargetRid target, HostInfo host, string? sysrootsRoot, string? buildKind)
    {
        if (!IsCrossHost(host) || !SysrootLayout.IsCrossDesktopRid(target))
            return false;

        if (string.Equals(buildKind, "moltenvk", StringComparison.OrdinalIgnoreCase)
            || string.Equals(buildKind, "single-c", StringComparison.OrdinalIgnoreCase))
            return false;

        return SysrootLayout.HasSysroot(sysrootsRoot, target);
    }

    private static bool IsCrossHost(HostInfo host) =>
        (host.IsWindows || host.IsLinux) && host.Architecture == Architecture.X64;

    private static PlatformNotSupportedException NativeRequirementException(TargetRid target, HostInfo host)
    {
        if (target.OperatingSystem == TargetOperatingSystem.Windows && !host.IsWindows)
            return new($"{target.Value} must be built on Windows.");

        if (target.OperatingSystem == TargetOperatingSystem.Linux && !host.IsLinux)
            return new($"{target.Value} must be built on Linux.");

        if (target.OperatingSystem == TargetOperatingSystem.MacOS && !host.IsMacOS)
            return new($"{target.Value} must be built on macOS.");

        var expected = target.Architecture == TargetArchitecture.X64 ? Architecture.X64 : Architecture.Arm64;
        return new($"{target.Value} must be built on a {expected} Linux host.");
    }
}
