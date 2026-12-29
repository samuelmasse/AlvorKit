namespace AlvorKit;

/// <summary>Tests machine-portability rules in <see cref="PortabilityPolicy"/>.</summary>
[TestClass]
public class PortabilityPolicyTest
{
    /// <summary>Allows C#-escaped relative paths and device prefixes while still rejecting real UNC paths.</summary>
    [TestMethod]
    public void UncPathCheckAllowsEscapedRelativePathsAndFlagsRealUncPaths()
    {
        using var workspace = TempWorkspace.Create();
        workspace.Write(
            "src/Game/Paths.cs",
            "namespace Game;\n"
            + "public class Paths\n"
            + "{\n"
            + "    public static ReadOnlySpan<byte> Embedded => \"levels\\\\a10\\\\a10\\0\"u8;\n"
            + "    public static string Relative => \"foo\\\\bar\\\\baz.bin\";\n"
            + "    public static string ParentRel => \"..\\\\DemoGame\\\\DemoGame.csproj\";\n"
            + "    public static string MacroRel => \"$(BindingsRoot)\\\\AlvorKit.GLFW\\\\AlvorKit.GLFW.csproj\";\n"
            + "    public static string PipeEscaped => \"\\\\\\\\.\\\\pipe\\\\alvor-demo\";\n"
            + "    public static string PipeVerbatim => @\"\\\\.\\pipe\\alvor-demo\";\n"
            + "    public static string EscapedUnc => \"\\\\\\\\server\\\\share\";\n" // portable-path-allow: synthetic UNC test fixture
            + "    public static string VerbatimUnc => @\"\\\\server\\share\";\n" // portable-path-allow: synthetic UNC test fixture
            + "    // portable-path-allow: test domain fixture\n"
            + "    public static string AllowedUnc => @\"\\\\allowed-server\\share\";\n" // portable-path-allow: synthetic UNC test fixture
            + "}\n");
        workspace.Write("config/deploy.yml", "share: \\\\buildserver\\drops\n"); // portable-path-allow: synthetic UNC test fixture

        var violations = RepositoryPolicy.FindPortabilityViolations(workspace.Root);

        Assert.HasCount(3, violations);
        Assert.IsTrue(violations.Any(v => v.StartsWith("src/Game/Paths.cs(10):", StringComparison.Ordinal)));
        Assert.IsTrue(violations.Any(v => v.StartsWith("src/Game/Paths.cs(11):", StringComparison.Ordinal)));
        Assert.IsTrue(violations.Any(v => v.StartsWith("config/deploy.yml(1):", StringComparison.Ordinal)));
    }

    /// <summary>
    /// Flags hand-rolled CLI parsing in src/ and scripts/ while allowing System.CommandLine, exemptions, and escape hatches.
    /// </summary>
    [TestMethod]
    public void ManualCliCheckFlagsHandRolledParsingAndHonorsExemptionsAndEscapeHatch()
    {
        using var workspace = TempWorkspace.Create();
        workspace.Write(
            "src/Game/BadCli.cs",
            "namespace Game;\n"
            + "public static class BadCli\n"
            + "{\n"
            + "    public static void Parse(string[] args)\n"
            + "    {\n"
            + "        var raw = Environment.GetCommandLineArgs();\n"
            + "        var idx = Array.IndexOf(args, \"--map\");\n"
            + "        var hasFlag = Array.Exists(args, a => a == \"--fast\");\n"
            + "        if (args[0] == \"--verbose\") return;\n"
            + "        foreach (var arg in args)\n"
            + "        {\n"
            + "            if (arg == \"--\") break;\n"
            + "            if (arg is \"-h\" or \"--help\") return;\n"
            + "        }\n"
            + "        // portable-cli-allow: intentional passthrough delimiter\n"
            + "        if (args[0] == \"--\") return;\n"
            + "        if (args[0] == \"--\") return; // portable-cli-allow: inline allow\n"
            + "        // Comment mentioning Environment.GetCommandLineArgs() and arg == \"--\"\n"
            + "    }\n"
            + "}\n");
        workspace.Write(
            "scripts/Tool/BadScript.cs",
            "namespace Game;\n"
            + "public static class BadScript\n"
            + "{\n"
            + "    public static void Run(string[] args)\n"
            + "    {\n"
            + "        if (args.Contains(\"--open\")) return;\n"
            + "    }\n"
            + "}\n");
        workspace.Write(
            "scripts/Tool/GoodScript.cs",
            "namespace Game;\n"
            + "public static class GoodScript\n"
            + "{\n"
            + "    public static int Run(string[] args)\n"
            + "    {\n"
            + "        var root = new RootCommand(\"Good tool\");\n"
            + "        root.Options.Add(new Option<bool>(\"--verbose\"));\n"
            + "        return root.Parse(args).Invoke();\n"
            + "    }\n"
            + "}\n");
        workspace.Write("src/AlvorKit.Config/Allowed.cs", "var x = Environment.GetCommandLineArgs();\n");
        workspace.Write("scripts/AlvorKit.Script.Build/Allowed.cs", "if (args[0] == \"--\") return;\n");
        workspace.Write("scripts/AlvorKit.Script.Lint/Allowed.cs", "if (arg == \"--\") return;\n");
        workspace.Write("tests/Game.Test/Allowed.cs", "var x = Environment.GetCommandLineArgs();\n");
        workspace.Write("bench/Game.Bench/Allowed.cs", "if (args[0] == \"--\") return;\n");

        var violations = RepositoryPolicy.FindPortabilityViolations(workspace.Root);

        Assert.HasCount(7, violations);
        Assert.IsTrue(violations.Any(v => v.StartsWith("src/Game/BadCli.cs(6):", StringComparison.Ordinal)));
        Assert.IsTrue(violations.Any(v => v.StartsWith("src/Game/BadCli.cs(7):", StringComparison.Ordinal)));
        Assert.IsTrue(violations.Any(v => v.StartsWith("src/Game/BadCli.cs(8):", StringComparison.Ordinal)));
        Assert.IsTrue(violations.Any(v => v.StartsWith("src/Game/BadCli.cs(9):", StringComparison.Ordinal)));
        Assert.IsTrue(violations.Any(v => v.StartsWith("src/Game/BadCli.cs(12):", StringComparison.Ordinal)));
        Assert.IsTrue(violations.Any(v => v.StartsWith("src/Game/BadCli.cs(13):", StringComparison.Ordinal)));
        Assert.IsTrue(violations.Any(v => v.StartsWith("scripts/Tool/BadScript.cs(6):", StringComparison.Ordinal)));
        Assert.IsFalse(violations.Any(v => v.Contains("GoodScript.cs", StringComparison.Ordinal)));
        Assert.IsFalse(violations.Any(v => v.Contains("Allowed.cs", StringComparison.Ordinal)));
    }
}
