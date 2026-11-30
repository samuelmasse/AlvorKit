namespace AlvorKit;

/// <summary>Tests native-only configs, shallow git-submodule clones, multi-output CMake builds, and MoltenVK planning.</summary>
[TestClass]
public class NativeOnlyAndMultiOutputTest
{
    /// <summary>Native-only packages without conf/bindgen.yml load metadata directly from conf/native-build.yml.</summary>
    [TestMethod]
    public void LibraryBuildContext_NativeOnlyWithoutBindgenYml_LoadsMetadataAndPlansGitClone()
    {
        var root = Path.Combine(Path.GetTempPath(), "alvor-native-only-" + Guid.NewGuid().ToString("N"));
        var conf = Path.Combine(root, "native", "slang", "conf");
        var version = Path.Combine(root, "native", "slang", "version");
        Directory.CreateDirectory(conf);
        Directory.CreateDirectory(version);
        File.WriteAllText(Path.Combine(root, "AlvorKit.Packages.props"), "<Project />");
        File.WriteAllText(Path.Combine(version, "TAG"), "2026.23");
        File.WriteAllText(Path.Combine(version, "REVISION"), "1");
        File.WriteAllText(Path.Combine(conf, "native-build.yml"), """
            kind: cmake
            nativeLibrary: slang-compiler
            workDir: slang-build
            sourceDir: slang-{tag}
            sourceGitUrl: https://github.com/shader-slang/slang.git
            sourceGitTag: v{tag}
            sourceSubmodules: true
            windows:
              cmakeGenerator: Ninja
              cmakeTargets:
                - slang
                - slang-glslang
              cmakeOutputs:
                - Release/bin/slang-compiler.dll
                - Release/bin/slang-glslang.dll
            linux:
              cmakeGenerator: Ninja
              cmakeTargets:
                - slang
                - slang-glslang
              cmakeOutputs:
                - Release/lib/libslang-compiler.so
                - Release/lib/libslang-glslang-{tag}.so
              allowedDependencies:
                - libc.so.6
            macos:
              cmakeGenerator: Ninja
              macDeploymentTarget: "13.3"
              cmakeTargets:
                - slang
                - slang-glslang
              cmakeOutputs:
                - Release/lib/libslang-compiler.dylib
                - Release/lib/libslang-glslang-{tag}.dylib
            """);

        try
        {
            var context = LibraryBuildContext.Load(new(root), "slang");

            Assert.AreEqual("2026.23.1", context.NativeVersion);
            Assert.AreEqual("slang-compiler", context.Metadata.NativeLibrary);

            var gitClone = SourceArchiveFetcher.PlanGitClone(context);
            Assert.IsNotNull(gitClone);
            Assert.AreEqual("git", gitClone.FileName);
            CollectionAssert.Contains(gitClone.Arguments.ToList(), "v2026.23");
            CollectionAssert.Contains(gitClone.Arguments.ToList(), "--recurse-submodules");
            CollectionAssert.Contains(gitClone.Arguments.ToList(), "--shallow-submodules");

            var winScript = WindowsBuildScripts.CMake(context, TargetRid.Parse("win-x64"), context.Build.Windows);
            StringAssert.Contains(winScript, "-G 'Ninja'");
            StringAssert.Contains(winScript, "slang-compiler.dll");
            StringAssert.Contains(winScript, "slang-glslang.dll");
            StringAssert.Contains(winScript, "--target");

            var linuxCommands = NativeBuildPlanner.CMakeLinuxCommands(context, TargetRid.Parse("linux-x64"), context.Build.Linux);
            Assert.AreEqual(4, linuxCommands.Count);
            CollectionAssert.Contains(linuxCommands[0].Arguments.ToList(), "Ninja");
            CollectionAssert.Contains(linuxCommands[1].Arguments.ToList(), "slang-glslang");
            StringAssert.EndsWith(linuxCommands[3].Arguments[0], "libslang-glslang-2026.23.so");

            var macCommands = NativeBuildPlanner.CMakeMacCommands(context, TargetRid.Parse("osx-arm64"), context.Build.MacOS);
            Assert.AreEqual(8, macCommands.Count);
            CollectionAssert.Contains(macCommands[0].Arguments.ToList(), "-DCMAKE_OSX_DEPLOYMENT_TARGET=13.3");
            Assert.AreEqual("install_name_tool", macCommands[2].FileName);
            Assert.AreEqual("strip", macCommands[3].FileName);
            Assert.AreEqual("codesign", macCommands[4].FileName);
            StringAssert.EndsWith(macCommands[7].Arguments[3], "libslang-glslang-2026.23.dylib");
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    /// <summary>MoltenVK runner executes fetchDependencies, make macos, lipo thin, install_name_tool, strip, and arch verification.</summary>
    [TestMethod]
    public async Task BuildAsync_MoltenVkMacOs_RunsExpectedPipeline()
    {
        var root = Path.Combine(Path.GetTempPath(), "alvor-mvk-test-" + Guid.NewGuid().ToString("N"));
        var conf = Path.Combine(root, "native", "moltenvk", "conf");
        var version = Path.Combine(root, "native", "moltenvk", "version");
        Directory.CreateDirectory(conf);
        Directory.CreateDirectory(version);
        File.WriteAllText(Path.Combine(root, "AlvorKit.Packages.props"), "<Project />");
        File.WriteAllText(Path.Combine(version, "TAG"), "1.4.2");
        File.WriteAllText(Path.Combine(version, "REVISION"), "1");
        File.WriteAllText(Path.Combine(conf, "native-build.yml"), """
            kind: moltenvk
            nativeLibrary: MoltenVK
            workDir: moltenvk-build
            sourceDir: moltenvk-{tag}
            sourceGitUrl: https://github.com/KhronosGroup/MoltenVK.git
            sourceGitTag: v{tag}
            """);

        var context = LibraryBuildContext.Load(new(root), "moltenvk");
        var processRunner = new RecordingProcessRunner
        {
            CaptureOutput = "libMoltenVK.dylib: Mach-O 64-bit dynamically linked shared library arm64\n",
        };

        try
        {
            var runner = new NativeBuildRunner(
                context,
                TargetRid.Parse("osx-arm64"),
                processRunner,
                new HostInfo(false, false, true, Architecture.Arm64));

            await runner.BuildAsync();

            var runFiles = processRunner.RunCommands.Select(static c => c.FileName).ToArray();
            CollectionAssert.AreEqual(
                new[] { "git", "/bin/bash", "make", "lipo", "install_name_tool", "strip", "codesign" },
                runFiles);
            CollectionAssert.AreEqual(
                new[] { "file", "otool" },
                processRunner.CaptureCommands.Select(static c => c.FileName).ToArray());
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    /// <summary>Checked-in repository native/slang and native/moltenvk manifests load and plan valid build commands.</summary>
    [TestMethod]
    public void RepositoryManifests_SlangAndMoltenVk_LoadAndPlanCleanly()
    {
        var layout = RepositoryLayout.FindFrom(AppContext.BaseDirectory);

        var slang = LibraryBuildContext.Load(layout, "slang");
        Assert.AreEqual("cmake", slang.Build.Kind);
        Assert.AreEqual("slang-compiler", slang.Metadata.NativeLibrary);
        Assert.IsNotNull(SourceArchiveFetcher.PlanGitClone(slang));
        StringAssert.Contains(WindowsBuildScripts.CMake(slang, TargetRid.Parse("win-x64"), slang.Build.Windows), "slang-compiler.dll");
        StringAssert.Contains(WindowsBuildScripts.CMake(slang, TargetRid.Parse("win-arm64"), slang.Build.Windows), "-vcvars_ver=14.44");
        Assert.AreEqual(4, NativeBuildPlanner.CMakeLinuxCommands(slang, TargetRid.Parse("linux-x64"), slang.Build.Linux).Count);
        Assert.AreEqual(8, NativeBuildPlanner.CMakeMacCommands(slang, TargetRid.Parse("osx-arm64"), slang.Build.MacOS).Count);

        var moltenVk = LibraryBuildContext.Load(layout, "moltenvk");
        Assert.AreEqual("moltenvk", moltenVk.Build.Kind);
        Assert.AreEqual("MoltenVK", moltenVk.Metadata.NativeLibrary);
        Assert.IsNotNull(SourceArchiveFetcher.PlanGitClone(moltenVk));
        Assert.AreEqual(6, NativeBuildPlanner.MoltenVkMacCommands(moltenVk, TargetRid.Parse("osx-arm64")).Count);
        Assert.AreEqual(6, NativeBuildPlanner.MoltenVkMacCommands(moltenVk, TargetRid.Parse("osx-x64")).Count);
    }
}
