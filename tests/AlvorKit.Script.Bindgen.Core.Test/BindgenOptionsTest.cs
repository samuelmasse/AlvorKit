namespace AlvorKit;

/// <summary>Covers bindgen command-line option parsing.</summary>
[TestClass]
public class BindgenOptionsTest
{
    /// <summary>No arguments generate all bindings without strict mode or an alternate output root.</summary>
    [TestMethod]
    public void Parse_DefaultsToAllLibraries()
    {
        var options = BindgenOptions.Parse([]);

        Assert.AreEqual("all", options.Selection);
        Assert.IsFalse(options.Strict);
        Assert.IsNull(options.OutputRoot);
    }

    /// <summary>Selection, strict mode, and generated-output root may be supplied together.</summary>
    [TestMethod]
    public void Parse_ReadsSelectionStrictModeAndOutputRoot()
    {
        var options = BindgenOptions.Parse(["freetype", "--strict", "--output-root", "out/bindgen-review/after"]);

        Assert.AreEqual("freetype", options.Selection);
        Assert.IsTrue(options.Strict);
        Assert.AreEqual("out/bindgen-review/after", options.OutputRoot);
    }

    /// <summary>The short output alias is accepted for local review commands.</summary>
    [TestMethod]
    public void Parse_ReadsOutputRootAlias()
    {
        var options = BindgenOptions.Parse(["--out", "out/bindgen-review/before"]);

        Assert.AreEqual("out/bindgen-review/before", options.OutputRoot);
    }

    /// <summary>The local setup shortcut targets the active generated binding root.</summary>
    [TestMethod]
    public void Parse_SetupLocal_ReturnsActiveLocalOutputRoot()
    {
        var options = BindgenOptions.Parse(["freetype", "--setup-local"]);

        Assert.AreEqual("freetype", options.Selection);
        Assert.AreEqual("out/bindgen", options.OutputRoot);
    }

    /// <summary>The local setup shortcut cannot be combined with a custom output root.</summary>
    [TestMethod]
    public void Parse_SetupLocalWithOutputRoot_Throws()
    {
        var exception = Assert.ThrowsException<ArgumentException>(
            () => BindgenOptions.Parse(["freetype", "--setup-local", "--output-root", "out/custom"]));

        StringAssert.Contains(exception.Message, "--setup-local cannot be combined with --output-root");
    }

    /// <summary>Unknown options fail fast instead of being treated as library selections.</summary>
    [TestMethod]
    public void Parse_RejectsUnknownOption()
    {
        var exception = Assert.ThrowsException<ArgumentException>(() => BindgenOptions.Parse(["--mystery"]));

        StringAssert.Contains(exception.Message, "Unrecognized command or argument '--mystery'");
    }

    /// <summary>Only one positional library selection is accepted.</summary>
    [TestMethod]
    public void Parse_RejectsExtraSelection()
    {
        var exception = Assert.ThrowsException<ArgumentException>(() => BindgenOptions.Parse(["freetype", "opengl"]));

        StringAssert.Contains(exception.Message, "Unrecognized command or argument 'opengl'");
    }

    /// <summary>Options that require values report a clear parser failure when the value is absent.</summary>
    [TestMethod]
    public void Parse_RejectsMissingOutputRoot()
    {
        var exception = Assert.ThrowsException<ArgumentException>(() => BindgenOptions.Parse(["--output-root"]));

        StringAssert.Contains(exception.Message, "Required argument missing for option: '--output-root'");
    }

    /// <summary>Environment variables and --dump-config work through the canonical bindgen ConfigBuilder.</summary>
    [TestMethod]
    public void CreateConfigBuilder_BindsEnvironmentAndDumpConfig()
    {
        var env = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
        {
            ["ALVORKIT_BINDGEN_STRICT"] = "true",
            ["ALVORKIT_BINDGEN_OUTPUT_ROOT"] = "out/env-bindgen",
        };

        var resolved = BindgenOptions.CreateConfigBuilder()
            .WithEnvironment(env)
            .Build(["freetype"]);

        Assert.IsNull(resolved.ErrorMessage);
        var options = BindgenOptions.FromConfig(resolved);
        Assert.AreEqual("freetype", options.Selection);
        Assert.IsTrue(options.Strict);
        Assert.AreEqual("out/env-bindgen", options.OutputRoot);

        var dump = BindgenOptions.CreateConfigBuilder()
            .WithEnvironment(env)
            .Build(["--dump-config"]);

        Assert.IsTrue(dump.Handled);
        Assert.AreEqual(0, dump.ExitCode);
        StringAssert.Contains(dump.OutputText, "ALVORKIT_BINDGEN_STRICT");
    }
}
