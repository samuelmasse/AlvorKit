namespace AlvorKit;

/// <summary>Tests command-line parsing for the math source generator.</summary>
[TestClass]
public sealed class MathsGenOptionsTest
{
    private static readonly string RepoRoot = Path.Combine(Path.GetTempPath(), "mathsgen-repo");

    /// <summary>No arguments generate into a non-active repository default output directory.</summary>
    [TestMethod]
    public void Parse_DefaultsToRepositoryOutputRoot()
    {
        var options = MathsGenOptions.Parse([], RepoRoot);

        Assert.AreEqual(Path.GetFullPath(Path.Combine(RepoRoot, "out", "generated", "mathgen")), options.OutputRoot);
    }

    /// <summary>The long output option overrides the generated output directory.</summary>
    [TestMethod]
    public void Parse_OutputRoot_ReturnsFullPath()
    {
        var options = MathsGenOptions.Parse(["--output-root", "out/custom"], RepoRoot);

        Assert.AreEqual(Path.GetFullPath("out/custom"), options.OutputRoot);
    }

    /// <summary>The short output alias shares the same parsing path as the long option.</summary>
    [TestMethod]
    public void Parse_OutputAlias_ReturnsFullPath()
    {
        var options = MathsGenOptions.Parse(["--output", "out/custom"], RepoRoot);

        Assert.AreEqual(Path.GetFullPath("out/custom"), options.OutputRoot);
    }

    /// <summary>The local setup shortcut targets the active generated primitives root.</summary>
    [TestMethod]
    public void Parse_SetupLocal_ReturnsActiveLocalOutputRoot()
    {
        var options = MathsGenOptions.Parse(["--setup-local"], RepoRoot);

        Assert.AreEqual(Path.GetFullPath(Path.Combine(RepoRoot, "out", "mathgen")), options.OutputRoot);
    }

    /// <summary>The local setup shortcut cannot be combined with a custom output root.</summary>
    [TestMethod]
    public void Parse_SetupLocalWithOutputRoot_Throws()
    {
        var exception = Assert.ThrowsExactly<ArgumentException>(
            () => MathsGenOptions.Parse(["--setup-local", "--output-root", "out/custom"], RepoRoot));

        StringAssert.Contains(exception.Message, "--setup-local cannot be combined with --output-root");
    }

    /// <summary>Generated help is handled by the command tree rather than parsed generator options.</summary>
    [TestMethod]
    public void Parse_Help_Throws()
    {
        Assert.ThrowsExactly<ArgumentException>(() => MathsGenOptions.Parse(["--help"], RepoRoot));
    }

    /// <summary>Unknown options fail fast so typos do not generate into the wrong location.</summary>
    [TestMethod]
    public void Parse_UnknownOption_Throws()
    {
        Assert.ThrowsExactly<ArgumentException>(() => MathsGenOptions.Parse(["--wat"], RepoRoot));
    }

    /// <summary>Output options require a directory value.</summary>
    [TestMethod]
    public void Parse_MissingOutputRoot_Throws()
    {
        Assert.ThrowsExactly<ArgumentException>(() => MathsGenOptions.Parse(["--output-root"], RepoRoot));
    }
}
