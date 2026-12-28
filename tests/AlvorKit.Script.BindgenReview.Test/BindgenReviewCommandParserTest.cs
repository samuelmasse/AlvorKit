namespace AlvorKit;

/// <summary>Tests command-line parsing for the bindgen review helper.</summary>
[TestClass]
public sealed class BindgenReviewCommandParserTest
{
    private static readonly string RepoRoot = Path.Combine(Path.GetTempPath(), "bindgen-review-repo");
    private static readonly string FallbackRoot = Path.Combine(Path.GetTempPath(), "bindgen-review-fallback");

    /// <summary>Start commands parse the selected library, case name, and repository root.</summary>
    [TestMethod]
    public void Parse_StartCommand_ReturnsValues()
    {
        var command = BindgenReviewCommandParser.Parse(
            ["start", "freetype", "--case", "overloads", "--repo-root", RepoRoot],
            FallbackRoot);

        Assert.AreEqual(BindgenReviewCommandKind.Start, command.Kind);
        Assert.AreEqual("freetype", command.Library);
        Assert.AreEqual("overloads", command.CaseName);
        Assert.AreEqual(Path.GetFullPath(RepoRoot), command.RepoRoot);
    }

    /// <summary>Finish commands parse the review root and keep flag.</summary>
    [TestMethod]
    public void Parse_FinishCommand_ReturnsValues()
    {
        var command = BindgenReviewCommandParser.Parse(
            ["finish", "out/bindgen-review/freetype-a1b2c", "--keep"],
            RepoRoot);

        Assert.AreEqual(BindgenReviewCommandKind.Finish, command.Kind);
        Assert.AreEqual("out/bindgen-review/freetype-a1b2c", command.ReviewRoot);
        Assert.IsTrue(command.Keep);
    }

    /// <summary>Parse-only calls require executable commands; the app command tree owns generated help.</summary>
    [TestMethod]
    public void Parse_HelpCommand_Throws()
    {
        Assert.ThrowsExactly<ArgumentException>(() => BindgenReviewCommandParser.Parse(["help"], FallbackRoot));
    }

    /// <summary>Public parse-only calls reject help aliases.</summary>
    [TestMethod]
    public void Parse_PublicHelp_Throws()
    {
        Assert.ThrowsExactly<ArgumentException>(() => BindgenReviewCommandParser.Parse([]));
        Assert.ThrowsExactly<ArgumentException>(() => BindgenReviewCommandParser.Parse(["-h"]));
    }

    /// <summary>Public parsing honors an explicit repository root before default discovery.</summary>
    [TestMethod]
    public void Parse_PublicWithRepoRoot_ReturnsRoot()
    {
        using var workspace = TempWorkspace.Create();

        var command = BindgenReviewCommandParser.Parse(["start", "freetype", "--repo-root", workspace.Root]);

        Assert.AreEqual(Path.GetFullPath(workspace.Root), command.RepoRoot);
    }

    /// <summary>Public parsing falls back to repository-root discovery when no root argument is supplied.</summary>
    [TestMethod]
    public void Parse_PublicWithoutRepoRoot_UsesDiscoveredRoot()
    {
        var command = BindgenReviewCommandParser.Parse(["start", "freetype"]);

        Assert.IsTrue(File.Exists(Path.Combine(command.RepoRoot, "AlvorKit.Packages.props")));
    }

    /// <summary>Command names map to the expected command kinds.</summary>
    [TestMethod]
    public void Parse_CommandKinds_ReturnExpectedValues()
    {
        Assert.AreEqual(
            BindgenReviewCommandKind.After,
            BindgenReviewCommandParser.Parse(["after", "out/bindgen-review/x"], RepoRoot).Kind);
        Assert.AreEqual(
            BindgenReviewCommandKind.Diff,
            BindgenReviewCommandParser.Parse(["diff", "out/bindgen-review/x"], RepoRoot).Kind);
        Assert.AreEqual(
            BindgenReviewCommandKind.Clean,
            BindgenReviewCommandParser.Parse(["clean", "out/bindgen-review/x"], RepoRoot).Kind);
    }

    /// <summary>Non-start commands reject case names because the manifest owns that value.</summary>
    [TestMethod]
    public void Parse_CaseOnDiff_Throws()
    {
        Assert.ThrowsExactly<ArgumentException>(
            () => BindgenReviewCommandParser.Parse(["diff", "out/bindgen-review/x", "--case", "x"], RepoRoot));
    }

    /// <summary>Only finish accepts keep because other commands do not delete review directories.</summary>
    [TestMethod]
    public void Parse_KeepOnClean_Throws()
    {
        Assert.ThrowsExactly<ArgumentException>(
            () => BindgenReviewCommandParser.Parse(["clean", "out/bindgen-review/x", "--keep"], RepoRoot));
    }

    /// <summary>Commands require exactly one positional argument.</summary>
    [TestMethod]
    public void Parse_MissingPositional_Throws()
    {
        Assert.ThrowsExactly<ArgumentException>(() => BindgenReviewCommandParser.Parse(["start"], RepoRoot));
    }

    /// <summary>Blank positional arguments are rejected before they can become paths.</summary>
    [TestMethod]
    public void Parse_BlankPositional_Throws()
    {
        Assert.ThrowsExactly<ArgumentException>(() => BindgenReviewCommandParser.Parse(["clean", " "], RepoRoot));
    }

    /// <summary>Unexpected extra positional arguments are rejected.</summary>
    [TestMethod]
    public void Parse_ExtraPositional_Throws()
    {
        Assert.ThrowsExactly<ArgumentException>(
            () => BindgenReviewCommandParser.Parse(["start", "freetype", "extra"], RepoRoot));
    }

    /// <summary>Unknown options are rejected so typos do not silently skip cleanup.</summary>
    [TestMethod]
    public void Parse_UnknownOption_Throws()
    {
        Assert.ThrowsExactly<ArgumentException>(
            () => BindgenReviewCommandParser.Parse(["start", "freetype", "--wat"], RepoRoot));
    }

    /// <summary>Missing option values produce a targeted error.</summary>
    [TestMethod]
    public void Parse_MissingOptionValue_Throws()
    {
        Assert.ThrowsExactly<ArgumentException>(
            () => BindgenReviewCommandParser.Parse(["start", "freetype", "--case"], RepoRoot));
    }

    /// <summary>Inline help options after a command point callers to the help command.</summary>
    [TestMethod]
    public void Parse_CommandHelpOption_Throws()
    {
        Assert.ThrowsExactly<ArgumentException>(
            () => BindgenReviewCommandParser.Parse(["start", "freetype", "--help"], RepoRoot));
    }

    /// <summary>Unknown command names are rejected.</summary>
    [TestMethod]
    public void Parse_UnknownCommand_Throws()
    {
        Assert.ThrowsExactly<ArgumentException>(
            () => BindgenReviewCommandParser.Parse(["wat", "freetype"], RepoRoot));
    }
}
