namespace AlvorKit;

/// <summary>Tests for LLVM cross-host dependency parsers, sysroot verification, and sync planning.</summary>
[TestClass]
public class SysrootAndCrossVerifyTest
{
    /// <summary>PE dependency parser extracts imported DLLs and rejects dynamic VC++ runtimes.</summary>
    [TestMethod]
    public void PeDependencies_ExtractsDllsAndRejectsDynamicCrt()
    {
        const string output = """
            Import {
              Name: KERNEL32.dll
            }
            Import {
              Name: VCRUNTIME140.dll
            }
            """;

        var deps = NativeDependencyVerifier.PeDependencies(output);
        CollectionAssert.AreEqual(new[] { "KERNEL32.dll", "VCRUNTIME140.dll" }, deps.ToArray());
        Assert.ThrowsExactly<InvalidOperationException>(() => NativeDependencyVerifier.EnsureStaticWindowsCrt(deps));
        NativeDependencyVerifier.EnsureStaticWindowsCrt(["KERNEL32.dll", "USER32.dll"]);
    }

    /// <summary>Mach-O header matcher validates ARM64 and x64 architectures from llvm-readobj output.</summary>
    [TestMethod]
    public void MachOArchitectureMatches_ValidatesExpectedArch()
    {
        Assert.IsTrue(NativeDependencyVerifier.MachOArchitectureMatches("Arch: aarch64\n", TargetRid.Parse("osx-arm64")));
        Assert.IsFalse(NativeDependencyVerifier.MachOArchitectureMatches("Arch: x86_64\n", TargetRid.Parse("osx-arm64")));
        Assert.IsTrue(NativeDependencyVerifier.MachOArchitectureMatches("Arch: x86_64\n", TargetRid.Parse("osx-x64")));
    }

    /// <summary>Cross-host verifier runs llvm-readobj for Linux ELF and Windows PE artifacts.</summary>
    [TestMethod]
    public async Task VerifyAsync_CrossBuild_UsesLlvmTools()
    {
        var workDir = "alvorkit-native-test-" + Guid.NewGuid().ToString("N");
        var root = TestRepositoryFactory.CreateCMakeLibrary("sample", workDir);
        try
        {
            var context = LibraryBuildContext.Load(new(root), "sample");
            var linuxRunner = new RecordingProcessRunner
            {
                CaptureOutput = "0x0001 (NEEDED) Shared library: [libc.so.6]\n",
            };
            await NativeBuildVerifier.VerifyAsync(
                context, TargetRid.Parse("linux-x64"), linuxRunner, context.Build.Linux, isCrossBuild: true);

            StringAssert.Contains(linuxRunner.CaptureCommands.Single().FileName, "llvm-readobj");
            CollectionAssert.Contains(linuxRunner.CaptureCommands.Single().Arguments.ToList(), "--elf-output-style=GNU");

            var winRunner = new RecordingProcessRunner { CaptureOutput = "  Name: KERNEL32.dll\n" };
            await NativeBuildVerifier.VerifyAsync(
                context, TargetRid.Parse("win-x64"), winRunner, context.Build.Windows, isCrossBuild: true);

            StringAssert.Contains(winRunner.CaptureCommands.Single().FileName, "llvm-readobj");
            CollectionAssert.Contains(winRunner.CaptureCommands.Single().Arguments.ToList(), "--coff-imports");
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    /// <summary>SysrootSyncer resolves host-specific defaults and validates target names.</summary>
    [TestMethod]
    public void SysrootSyncer_ResolveTargetNames_HandlesDefaultsAndAliases()
    {
        var winHost = new HostInfo(true, false, false, Architecture.X64);
        var linuxHost = new HostInfo(false, true, false, Architecture.X64);

        CollectionAssert.AreEqual(new[] { "linux-x64", "macos" }, SysrootSyncer.ResolveTargetNames(null, winHost).ToArray());
        CollectionAssert.AreEqual(new[] { "win-x64", "linux-x64", "macos" }, SysrootSyncer.ResolveTargetNames(null, linuxHost).ToArray());
        CollectionAssert.AreEqual(new[] { "macos" }, SysrootSyncer.ResolveTargetNames("osx-arm64", winHost).ToArray());
        Assert.ThrowsExactly<ArgumentException>(() => SysrootSyncer.ResolveTargetNames("invalid-rid", winHost));
    }

    /// <summary>SysrootSyncer computes SHA-256 and builds gh release download commands accurately.</summary>
    [TestMethod]
    public void SysrootSyncer_BuildDownloadCommandAndHash_ProduceExpectedResults()
    {
        using var workspace = TempWorkspace.Create("sysroot-sync-hash");
        var file = workspace.Write("sample.bin", "hello");

        Assert.AreEqual(
            "2cf24dba5fb0a30e26e83b2ac5b9e29e1b161e5c1fa7425e73043362938b9824",
            SysrootSyncer.ComputeSha256(file));

        var cmd = SysrootSyncer.BuildDownloadCommand("samuelmasse/llvm-sysroots", "v2026.1", "linux-x64.tar.gz", workspace.Root, null);
        Assert.AreEqual("gh", cmd.FileName);
        CollectionAssert.Contains(cmd.Arguments.ToList(), "v2026.1");
        CollectionAssert.Contains(cmd.Arguments.ToList(), "samuelmasse/llvm-sysroots");
        CollectionAssert.Contains(cmd.Arguments.ToList(), "linux-x64.tar.gz");
    }
}
