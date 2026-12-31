namespace AlvorKit;

/// <summary>Tests for native build command-line parsing.</summary>
[TestClass]
public class CliParserTest
{
    /// <summary>Parse-only requests require a concrete command.</summary>
    [TestMethod]
    public void Parse_NoArgs_Throws()
    {
        Assert.ThrowsExactly<ArgumentException>(() => CliParser.Parse([]));
    }

    /// <summary>Parse-only helpers reject generated help instead of writing it to test output.</summary>
    [TestMethod]
    public void Parse_Help_Throws()
    {
        Assert.ThrowsExactly<ArgumentException>(() => CliParser.Parse(["--help"]));
    }

    /// <summary>Build accepts --rid value syntax.</summary>
    [TestMethod]
    public void Parse_BuildWithRidValue_ReturnsBuildRequest()
    {
        var request = CliParser.Parse(["build", "fastnoise2", "--rid", "linux-x64"]);

        Assert.AreEqual(CliCommand.Build, request.Command);
        Assert.AreEqual("fastnoise2", request.Selection);
        Assert.AreEqual("linux-x64", request.Rid);
    }

    /// <summary>Build accepts --rid=value syntax.</summary>
    [TestMethod]
    public void Parse_BuildWithRidEquals_ReturnsBuildRequest()
    {
        var request = CliParser.Parse(["build", "all", "--rid=osx-arm64"]);

        Assert.AreEqual("all", request.Selection);
        Assert.AreEqual("osx-arm64", request.Rid);
    }

    /// <summary>Verify requires one library and a target runtime identifier.</summary>
    [TestMethod]
    public void Parse_VerifyWithRid_ReturnsVerifyRequest()
    {
        var request = CliParser.Parse(["verify", "fastnoise2", "--rid", "linux-arm"]);

        Assert.AreEqual(CliCommand.Verify, request.Command);
        Assert.AreEqual("fastnoise2", request.Selection);
        Assert.AreEqual("linux-arm", request.Rid);
    }

    /// <summary>Commands with missing positional arguments produce useful errors.</summary>
    [TestMethod]
    public void Parse_VersionWithoutLibrary_Throws()
    {
        Assert.ThrowsExactly<ArgumentException>(() => CliParser.Parse(["version"]));
    }

    /// <summary>List and version commands parse without target runtime options.</summary>
    [TestMethod]
    public void Parse_ListAndVersion_ReturnRequests()
    {
        Assert.AreEqual(CliCommand.List, CliParser.Parse(["list"]).Command);

        var version = CliParser.Parse(["version", "fastnoise2"]);

        Assert.AreEqual(CliCommand.Version, version.Command);
        Assert.AreEqual("fastnoise2", version.Selection);
    }

    /// <summary>Invalid commands and missing option values produce argument errors.</summary>
    [TestMethod]
    public void Parse_InvalidInput_Throws()
    {
        Assert.ThrowsExactly<ArgumentException>(() => CliParser.Parse(["build"]));
        Assert.ThrowsExactly<ArgumentException>(() => CliParser.Parse(["build", "fastnoise2", "--rid"]));
        Assert.ThrowsExactly<ArgumentException>(() => CliParser.Parse(["verify", "fastnoise2"]));
        Assert.ThrowsExactly<ArgumentException>(() => CliParser.Parse(["verify-profiler", "--rid", "win-x64"]));
        Assert.ThrowsExactly<ArgumentException>(() => CliParser.Parse(["verify-profiler", "--library", "a.dll"]));
        Assert.ThrowsExactly<ArgumentException>(() => CliParser.Parse(["publish"]));
    }

    /// <summary>Verify-profiler parses required library path and runtime identifier options.</summary>
    [TestMethod]
    public void Parse_VerifyProfiler_ReturnsRequest()
    {
        var request = CliParser.Parse(["verify-profiler", "--library", "out/profiler.dll", "--rid", "win-x64"]);

        Assert.AreEqual(CliCommand.VerifyProfiler, request.Command);
        Assert.AreEqual("out/profiler.dll", request.LibraryPath);
        Assert.AreEqual("win-x64", request.Rid);
    }

    /// <summary>Clangd-db parses with no required arguments.</summary>
    [TestMethod]
    public void Parse_ClangdDb_ReturnsRequest()
    {
        var request = CliParser.Parse(["clangd-db"]);

        Assert.AreEqual(CliCommand.ClangdDb, request.Command);
        Assert.IsNull(request.Selection);
        Assert.IsNull(request.Rid);
        Assert.IsNull(request.LibraryPath);
    }

    /// <summary>Sysroots status and sync parse optional override flags.</summary>
    [TestMethod]
    public void Parse_SysrootsSubcommands_ReturnRequests()
    {
        var status = CliParser.Parse(["sysroots", "status", "--dir", "out/sysroots"]);
        Assert.AreEqual(CliCommand.SysrootsStatus, status.Command);
        Assert.AreEqual("out/sysroots", status.Sysroots!.Directory);

        var sync = CliParser.Parse([
            "sysroots", "sync",
            "--repo", "samuelmasse/llvm-sysroots",
            "--tag", "v2026.1",
            "--target", "linux-x64",
            "--dir", "out/sysroots",
        ]);
        Assert.AreEqual(CliCommand.SysrootsSync, sync.Command);
        Assert.AreEqual("samuelmasse/llvm-sysroots", sync.Sysroots!.Repository);
        Assert.AreEqual("v2026.1", sync.Sysroots.Tag);
        Assert.AreEqual("linux-x64", sync.Sysroots.Target);
        Assert.AreEqual("out/sysroots", sync.Sysroots.Directory);
    }
}
