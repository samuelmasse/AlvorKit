namespace AlvorKit;

/// <summary>Tests for host and target compatibility checks (native and LLVM cross-sysroots).</summary>
[TestClass]
public class HostCompatibilityTest
{
    /// <summary>Matching Linux x64 host and target are accepted.</summary>
    [TestMethod]
    public void EnsureCanBuild_MatchingLinuxHost_Allows()
    {
        HostCompatibility.EnsureCanBuild(TargetRid.Parse("linux-x64"), new(false, true, false, Architecture.X64));
    }

    /// <summary>Wrong operating systems without sysroots are rejected before a build starts.</summary>
    [TestMethod]
    public void EnsureCanBuild_WindowsTargetOnLinux_Throws()
    {
        Assert.ThrowsExactly<PlatformNotSupportedException>(
            () => HostCompatibility.EnsureCanBuild(TargetRid.Parse("win-x64"), new(false, true, false, Architecture.X64)));
    }

    /// <summary>Linux arm cross builds are allowed on Linux hosts.</summary>
    [TestMethod]
    public void EnsureCanBuild_LinuxArmOnArm64Linux_Allows()
    {
        HostCompatibility.EnsureCanBuild(TargetRid.Parse("linux-arm"), new(false, true, false, Architecture.Arm64));
    }

    /// <summary>Linux native builds require matching Linux host architecture except for arm cross builds.</summary>
    [TestMethod]
    public void EnsureCanBuild_LinuxNativeWrongArchitecture_Throws()
    {
        Assert.ThrowsExactly<PlatformNotSupportedException>(
            () => HostCompatibility.EnsureCanBuild(TargetRid.Parse("linux-arm64"), new(false, true, false, Architecture.X64)));
    }

    /// <summary>Linux and macOS targets reject hosts on the wrong operating system when no sysroot is present.</summary>
    [TestMethod]
    public void EnsureCanBuild_WrongOperatingSystems_Throw()
    {
        Assert.ThrowsExactly<PlatformNotSupportedException>(
            () => HostCompatibility.EnsureCanBuild(TargetRid.Parse("linux-x64"), new(true, false, false, Architecture.X64)));
        Assert.ThrowsExactly<PlatformNotSupportedException>(
            () => HostCompatibility.EnsureCanBuild(TargetRid.Parse("osx-x64"), new(false, true, false, Architecture.X64)));
    }

    /// <summary>Windows x64 and Linux x64 hosts can cross-build all 4 desktop RIDs when matching sysroots exist.</summary>
    [TestMethod]
    public void EnsureCanBuild_CrossDesktopRidsWithPopulatedSysroots_Allows()
    {
        using var workspace = TempWorkspace.Create("host-compat-sysroots");
        workspace.Write("win-x64/sdk/include/ucrt/stdlib.h", "");
        workspace.Write("linux-x64/usr/include/stdlib.h", "");
        workspace.Write("macos/MacOSX.sdk/usr/include/stdlib.h", "");

        var winHost = new HostInfo(true, false, false, Architecture.X64);
        var linuxHost = new HostInfo(false, true, false, Architecture.X64);

        foreach (var ridName in new[] { "win-x64", "linux-x64", "osx-arm64", "osx-x64" })
        {
            var rid = TargetRid.Parse(ridName);
            HostCompatibility.EnsureCanBuild(rid, winHost, workspace.Root, "cmake");
            HostCompatibility.EnsureCanBuild(rid, linuxHost, workspace.Root, "cmake");
        }

        Assert.IsTrue(HostCompatibility.ShouldUseCrossToolchain(TargetRid.Parse("linux-x64"), winHost, workspace.Root, "cmake"));
        Assert.IsFalse(HostCompatibility.ShouldUseCrossToolchain(TargetRid.Parse("win-x64"), winHost, workspace.Root, "cmake"));
        Assert.IsTrue(HostCompatibility.ShouldUseCrossToolchain(TargetRid.Parse("win-x64"), linuxHost, workspace.Root, "cmake"));
        Assert.IsTrue(HostCompatibility.ShouldUseCrossToolchain(TargetRid.Parse("osx-arm64"), linuxHost, workspace.Root, "cmake"));
    }

    /// <summary>MoltenVK always requires a native macOS host even when a macOS SDK sysroot exists.</summary>
    [TestMethod]
    public void EnsureCanBuild_MoltenVkOnNonMac_ThrowsEvenWithSysroot()
    {
        using var workspace = TempWorkspace.Create("host-compat-mvk");
        workspace.Write("macos/MacOSX.sdk/usr/include/stdlib.h", "");

        Assert.ThrowsExactly<PlatformNotSupportedException>(() => HostCompatibility.EnsureCanBuild(
            TargetRid.Parse("osx-arm64"),
            new(true, false, false, Architecture.X64),
            workspace.Root,
            "moltenvk"));
    }
}
