namespace AlvorKit;

/// <summary>Tests CoreCLR header resolution and compilation database entry generation for clangd.</summary>
[TestClass]
public class ClangdDatabaseGeneratorTest
{
    // portable-path-allow: synthetic Windows MSVC toolchain path fixture
    private const string SyntheticVsRoot = @"C:\VS";

    /// <summary>Prefers an explicit ALVORKIT_CORECLR_SOURCE override and falls back to out/upstream tag folders.</summary>
    [TestMethod]
    public void FindCoreClrSourceResolvesOverrideAndDefaultLocations()
    {
        using var workspace = TempWorkspace.Create("clangd-coreclr");
        workspace.Write("out/upstream/dotnet-runtime-v10.0.9/src/coreclr/inc/cor.h", "");
        workspace.Write("out/upstream/dotnet-runtime-v10.0.9/src/coreclr/pal/prebuilt/inc/corprof.h", "");
        workspace.Write("custom/src/coreclr/inc/cor.h", "");
        workspace.Write("custom/src/coreclr/pal/prebuilt/inc/corprof.h", "");

        var fromOverride = ClangdToolchainLocator.FindCoreClrSource(
            workspace.Root,
            "v10.0.9",
            Path.Combine(workspace.Root, "custom"));
        var fromDefault = ClangdToolchainLocator.FindCoreClrSource(workspace.Root, "v10.0.9", null);

        Assert.AreEqual(Path.Combine(workspace.Root, "custom"), fromOverride);
        Assert.AreEqual(Path.Combine(workspace.Root, "out", "upstream", "dotnet-runtime-v10.0.9"), fromDefault);
        Assert.ThrowsExactly<InvalidOperationException>(() =>
            ClangdToolchainLocator.FindCoreClrSource(workspace.Root, "v99.0.0", null));
    }

    /// <summary>Builds compile commands for profiler C++, FastNoise2 C, and miniaudio C sources on Windows and Linux.</summary>
    [TestMethod]
    public void BuildEntriesCoversProfilerFastNoiseAndMiniaudioSources()
    {
        using var workspace = TempWorkspace.Create("clangd-entries");
        workspace.Write("native/interception-profiler/src/profiler.cpp", "");
        workspace.Write("native/fastnoise2/verify/smoke.c", "");
        workspace.Write("native/miniaudio/src/miniaudio_shim.c", "");
        workspace.Write("native/miniaudio/version/TAG", "0.11.22\n");
        var coreClr = Path.Combine(workspace.Root, "out", "upstream", "dotnet-runtime");

        var winEntries = ClangdDatabaseGenerator.BuildEntries(
            workspace.Root,
            SyntheticVsRoot + @"\VC\Tools\Llvm\x64\bin\clang-cl.exe",
            true,
            false,
            coreClr,
            [SyntheticVsRoot + @"\VC\Tools\MSVC\14.44\include"]);
        var linuxEntries = ClangdDatabaseGenerator.BuildEntries(
            workspace.Root,
            "/usr/bin/clang++",
            false,
            true,
            coreClr,
            []);

        Assert.HasCount(3, winEntries);
        Assert.IsTrue(winEntries[0].Arguments.Contains("/std:c++20"));
        Assert.IsTrue(winEntries[0].Arguments.Any(arg =>
            arg.StartsWith("/imsvc" + SyntheticVsRoot + @"\VC\Tools\MSVC", StringComparison.Ordinal)));
        Assert.IsTrue(winEntries[2].Arguments.Any(arg => arg.Contains("miniaudio-0.11.22", StringComparison.Ordinal)));

        Assert.HasCount(3, linuxEntries);
        Assert.IsTrue(linuxEntries[0].Arguments.Contains("-std=c++20"));
        Assert.IsTrue(linuxEntries[1].Arguments.Contains("-std=c17"));
        Assert.ThrowsExactly<PlatformNotSupportedException>(() =>
            ClangdDatabaseGenerator.BuildEntries(workspace.Root, "/usr/bin/clang++", false, false, coreClr, []));
    }
}
