namespace AlvorKit;

/// <summary>Tests repository-wide file policy discovery.</summary>
[TestClass]
public class RepositoryPolicyTest
{
    /// <summary>Minimal valid manifest used by agent-policy graph tests.</summary>
    private const string ValidAgentPolicyManifest = """
        {
          "budgets": {
            "AGENTS.md": { "maxBytes": 1000, "maxLines": 1000 },
            "docs/GameRepositoryInstructions.md": { "maxBytes": 1000, "maxLines": 1000 }
          },
          "rootExposedRules": ["CORE-001"],
          "rules": [
            { "id": "CORE-001", "owner": "AGENTS.md" }
          ],
          "modules": [
            { "id": "CSHARP", "path": "docs/AgentRules/CSharp.md" }
          ],
          "overrides": []
        }
        """;

    /// <summary>Finds hand-authored AssemblyInfo files while ignoring generated and similarly named files.</summary>
    [TestMethod]
    public void FindAssemblyInfoFilesFindsOnlyHandAuthoredFiles()
    {
        using var workspace = TempWorkspace.Create();
        workspace.Write("AssemblyInfo.cs", "public sealed class RootAssemblyInfo;");
        workspace.Write("src/Game/AssemblyInfo.cs", "public sealed class GameAssemblyInfo;");
        workspace.Write("src/Game/Game.AssemblyInfo.cs", "public sealed class GeneratedAssemblyInfo;");
        workspace.Write("obj/Game/AssemblyInfo.cs", "public sealed class IntermediateAssemblyInfo;");
        workspace.Write("tmp/AssemblyInfo.cs", "public sealed class TemporaryAssemblyInfo;");

        var files = RepositoryPolicy.FindAssemblyInfoFiles(workspace.Root);

        CollectionAssert.AreEqual(
            new[] { "AssemblyInfo.cs", "src/Game/AssemblyInfo.cs" },
            files.ToArray());
    }

    /// <summary>Restricts repository policy checks to selected files during scoped lint.</summary>
    [TestMethod]
    public void FindAssemblyInfoFilesHonorsLintScope()
    {
        using var workspace = TempWorkspace.Create();
        workspace.Write("src/Game/AssemblyInfo.cs", "public sealed class GameAssemblyInfo;");
        workspace.Write("src/Game/Game.cs", "public sealed class Game;");
        var scope = LintScope.FromPatterns(workspace.Root, ["src/Game/Game.cs"]);

        var files = RepositoryPolicy.FindAssemblyInfoFiles(workspace.Root, scope);

        Assert.IsEmpty(files);
    }

    /// <summary>Finds checked expressions in C# source and source templates without matching prose or string literals.</summary>
    [TestMethod]
    public void FindCheckedKeywordUsagesFindsOnlyCode()
    {
        using var workspace = TempWorkspace.Create();
        var keyword = "check" + "ed";
        workspace.Write("src/Game/Game.cs", $"var value = {keyword}(1 + 1);");
        workspace.Write("res/templates/value.csfrag.tmpl", $"return {keyword}((uint)value);");
        workspace.Write("tests/GameTest.cs", $"var source = \"{keyword}(value)\"; // {keyword}(value)");

        var usages = RepositoryPolicy.FindCheckedKeywordUsages(workspace.Root);

        CollectionAssert.AreEqual(
            new[]
            {
                new RepositoryKeywordUsage("res/templates/value.csfrag.tmpl", 1, 8),
                new RepositoryKeywordUsage("src/Game/Game.cs", 1, 13),
            },
            usages.ToArray());
    }

    /// <summary>Restricts checked keyword discovery to the selected C# lint scope.</summary>
    [TestMethod]
    public void FindCheckedKeywordUsagesHonorsLintScope()
    {
        using var workspace = TempWorkspace.Create();
        var keyword = "check" + "ed";
        workspace.Write("src/Game/A.cs", $"var first = {keyword}(1 + 1);");
        workspace.Write("src/Game/B.cs", $"var second = {keyword}(2 + 2);");
        var scope = LintScope.FromPatterns(workspace.Root, ["src/Game/B.cs"]);

        var usages = RepositoryPolicy.FindCheckedKeywordUsages(workspace.Root, scope);

        CollectionAssert.AreEqual(
            new[] { new RepositoryKeywordUsage("src/Game/B.cs", 1, 14) },
            usages.ToArray());
    }

    /// <summary>Accepts root namespaces and rejects subnamespaces and authored global types.</summary>
    [TestMethod]
    public void FindNamespaceViolationsEnforcesSingleRootNamespace()
    {
        using var workspace = TempWorkspace.Create();
        GitRepositoryFixture.Initialize(workspace.Root);
        workspace.Write("src/Game/Game.csproj", "<Project />");
        workspace.Write("src/Root.cs", "namespace Game; public sealed class Root;");
        workspace.Write("src/Nested.cs", "namespace Game.Feature; public sealed class Nested;");
        workspace.Write("src/Global.cs", "public sealed class Global;");

        var violations = RepositoryPolicy.FindNamespaceViolations(workspace.Root);

        Assert.HasCount(2, violations);
        Assert.IsTrue(violations.Any(value => value.Contains("namespace 'Game.Feature' must be 'Game'", StringComparison.Ordinal)));
        Assert.IsTrue(violations.Any(value => value.Contains("namespace '<global>' must be 'Game'", StringComparison.Ordinal)));
    }

    /// <summary>Uses the starter root in new-game source and permits exact external namespace contracts.</summary>
    [TestMethod]
    public void FindNamespaceViolationsAllowsTemplatesAndExternalContracts()
    {
        using var workspace = TempWorkspace.Create();
        GitRepositoryFixture.Initialize(workspace.Root);
        workspace.Write("src/AlvorKit/AlvorKit.csproj", "<Project />");
        workspace.Write("res/templates/new-game/source/src/Game.cs", "namespace AlvorStarter; public sealed class Game;");
        workspace.Write("src/Generator/IsExternalInit.cs",
            "namespace System.Runtime.CompilerServices; public sealed class IsExternalInit;");

        var violations = RepositoryPolicy.FindNamespaceViolations(workspace.Root);

        Assert.IsEmpty(violations);
    }

    /// <summary>Accepts a complete, budgeted agent-policy graph with an inert starter payload.</summary>
    [TestMethod]
    public void FindAgentPolicyViolationsAcceptsValidGraph()
    {
        using var workspace = TempWorkspace.Create();
        workspace.Write("AGENTS.md", "# Instructions\n\nCORE-001\n");
        workspace.Write("docs/GameRepositoryInstructions.md", "# Games\n");
        workspace.Write("docs/AgentRules/CSharp.md", "# C#\n\n## Scope\n\nC# source.\n");
        workspace.Write("res/templates/new-game/source/AGENTS.md.template", "# Generated instructions\n");
        workspace.Write("docs/AgentRules/RuleManifest.json", ValidAgentPolicyManifest);

        var violations = RepositoryPolicy.FindAgentPolicyViolations(workspace.Root);

        Assert.IsEmpty(violations);
    }

    /// <summary>Reports missing modules, hidden root rules, exceeded budgets, and active template payloads.</summary>
    [TestMethod]
    public void FindAgentPolicyViolationsReportsInvalidGraph()
    {
        using var workspace = TempWorkspace.Create();
        workspace.Write("AGENTS.md", "# Instructions that exceed the declared budget\n");
        workspace.Write("docs/GameRepositoryInstructions.md", "# Games\n");
        workspace.Write("res/templates/new-game/source/AGENTS.md", "# Accidentally active\n");
        workspace.Write("docs/AgentRules/RuleManifest.json", ValidAgentPolicyManifest.Replace("1000", "10", StringComparison.Ordinal));

        var violations = RepositoryPolicy.FindAgentPolicyViolations(workspace.Root);

        Assert.IsTrue(violations.Any(value => value.Contains("exceeds", StringComparison.Ordinal)));
        Assert.IsTrue(violations.Any(value => value.Contains("registered agent-policy module does not exist", StringComparison.Ordinal)));
        Assert.IsTrue(violations.Any(value => value.Contains("CORE-001", StringComparison.Ordinal)));
        Assert.IsTrue(violations.Any(value => value.Contains("must be inert", StringComparison.Ordinal)));
        Assert.IsTrue(violations.Any(value => value.Contains("inert instruction payload is missing", StringComparison.Ordinal)));
    }

    /// <summary>Reports broken policy links and overrides that reference unregistered rules.</summary>
    [TestMethod]
    public void FindAgentPolicyViolationsReportsBrokenLinksAndOverrides()
    {
        using var workspace = TempWorkspace.Create();
        workspace.Write("AGENTS.md", "# Instructions\n\nCORE-001\n");
        workspace.Write("docs/GameRepositoryInstructions.md", "# Games\n");
        workspace.Write("docs/AgentRules/CSharp.md", "# C#\n\n## Scope\n\n[Missing](../Missing.md)\n");
        workspace.Write("res/templates/new-game/source/AGENTS.md.template", "# Generated instructions\n");
        var manifest = ValidAgentPolicyManifest.Replace(
            "\"overrides\": []",
            "\"overrides\": [{ \"rule\": \"CORE-001\", \"overrides\": \"MISSING-001\" }]",
            StringComparison.Ordinal);
        workspace.Write("docs/AgentRules/RuleManifest.json", manifest);

        var violations = RepositoryPolicy.FindAgentPolicyViolations(workspace.Root);

        Assert.IsTrue(violations.Any(value => value.Contains("Markdown link target", StringComparison.Ordinal)));
        Assert.IsTrue(violations.Any(value => value.Contains("override target 'MISSING-001'", StringComparison.Ordinal)));
    }

    /// <summary>Accepts a desktop game repository with release, Dev, Package, PackageAndRun, and root targets.</summary>
    [TestMethod]
    public void FindGameLaunchViolationsAcceptsCompliantGameRepository()
    {
        using var workspace = TempWorkspace.Create();
        GitRepositoryFixture.Initialize(workspace.Root);
        workspace.Write(
            "Directory.Build.targets",
            "<Project><Import Project=\"$(AlvorKitRoot)build\\AlvorKit.Icon.targets\" />"
            + "<Import Project=\"$(AlvorKitRoot)build\\AlvorKit.Package.targets\" /></Project>");
        workspace.Write(
            "src/DemoGame/DemoGame.csproj",
            "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><OutputType>WinExe</OutputType></PropertyGroup>"
            + "<ItemGroup><ProjectReference Include=\"$(AlvorKitRoot)src\\AlvorKit.Engine.Loop\\AlvorKit.Engine.Loop.csproj\" /></ItemGroup></Project>");
        workspace.Write(
            "scripts/DemoGame.Dev/DemoGame.Dev.csproj",
            "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><OutputType>Exe</OutputType><WorkspaceStartup>true</WorkspaceStartup></PropertyGroup>"
            + "<ItemGroup><ProjectReference Include=\"$(AlvorKitRoot)src\\AlvorKit.Engine.Bridge\\AlvorKit.Engine.Bridge.csproj\" /></ItemGroup></Project>");
        workspace.Write(
            "scripts/DemoGame.Package/DemoGame.Package.csproj",
            "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><OutputType>Exe</OutputType></PropertyGroup>"
            + "<ItemGroup><ProjectReference Include=\"$(AlvorKitRoot)src\\AlvorKit.Packaging\\AlvorKit.Packaging.csproj\" /></ItemGroup></Project>");
        workspace.Write(
            "scripts/DemoGame.PackageAndRun/DemoGame.PackageAndRun.csproj",
            "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><OutputType>Exe</OutputType></PropertyGroup>"
            + "<ItemGroup><ProjectReference Include=\"..\\DemoGame.Package\\DemoGame.Package.csproj\" /></ItemGroup></Project>");

        var violations = RepositoryPolicy.FindGameLaunchViolations(workspace.Root);

        Assert.IsEmpty(violations);
    }

    /// <summary>Reports non-WinExe release, missing Dev/Package scripts, missing AlvorBridge, and missing root targets.</summary>
    [TestMethod]
    public void FindGameLaunchViolationsReportsNonCompliantGameRepository()
    {
        using var workspace = TempWorkspace.Create();
        GitRepositoryFixture.Initialize(workspace.Root);
        workspace.Write(
            "src/DemoGame/DemoGame.csproj",
            "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><OutputType>Exe</OutputType></PropertyGroup>"
            + "<ItemGroup><ProjectReference Include=\"$(AlvorKitRoot)src\\AlvorKit.Engine.Loop\\AlvorKit.Engine.Loop.csproj\" />"
            + "<ProjectReference Include=\"$(AlvorKitRoot)src\\AlvorKit.Engine.Bridge\\AlvorKit.Engine.Bridge.csproj\" /></ItemGroup></Project>");

        var violations = RepositoryPolicy.FindGameLaunchViolations(workspace.Root);

        Assert.IsTrue(violations.Any(value => value.Contains("<OutputType>WinExe</OutputType>", StringComparison.Ordinal)));
        Assert.IsTrue(violations.Any(value => value.Contains("must not reference AlvorBridge", StringComparison.Ordinal)));
        Assert.IsTrue(violations.Any(value => value.Contains("scripts/DemoGame.Dev/DemoGame.Dev.csproj", StringComparison.Ordinal)));
        Assert.IsTrue(violations.Any(value => value.Contains("scripts/DemoGame.Package/DemoGame.Package.csproj", StringComparison.Ordinal)));
        Assert.IsTrue(violations.Any(value => value.Contains("scripts/DemoGame.PackageAndRun/DemoGame.PackageAndRun.csproj", StringComparison.Ordinal)));
        Assert.IsTrue(violations.Any(value => value.Contains("Directory.Build.targets", StringComparison.Ordinal)));
    }

    /// <summary>Accepts a desktop game repository with standard root config files and a pinned CI workflow.</summary>
    [TestMethod]
    public void FindGameRepositoryStandardViolationsAcceptsCompliantGameRepository()
    {
        using var workspace = TempWorkspace.Create();
        GitRepositoryFixture.Initialize(workspace.Root);
        WriteMinimalDesktopGame(workspace);
        workspace.Write(".editorconfig", "root = true\n");
        workspace.Write(".gitattributes", "* text=auto eol=lf\n");
        workspace.Write(".gitignore", ".vs/\n.vscode/\nbin/\ndist/\nobj/\nout/\ntmp/\n/*.slnx\n/*.code-workspace\n");
        workspace.Write("AGENTS.md", "Read ../AlvorKit/docs/GameRepositoryInstructions.md.\n");
        workspace.Write(
            "Directory.Build.props",
            "<Project><PropertyGroup><InvariantGlobalization>true</InvariantGlobalization>"
            + "<SatelliteResourceLanguages>en</SatelliteResourceLanguages>"
            + "<TreatWarningsAsErrors>true</TreatWarningsAsErrors></PropertyGroup></Project>");
        workspace.Write("README.md", "# DemoGame\n");
        workspace.Write("global.json", "{}\n");
        workspace.Write(
            ".github/workflows/ci.yml",
            "uses: actions/checkout@3d3c42e5aac5ba805825da76410c181273ba90b1\n"
            + "persist-credentials: false\n"
            + "uses: actions/setup-dotnet@a98b56852c35b8e3190ac28c8c2271da59106c68\n"
            + "dotnet run --project scripts/DemoGame.Package -- --current --verify\n"
            + "GITHUB_TOKEN: ${{ github.token }}\n"
            + "dotnet run --project scripts/AlvorKit.Script.Lint -- --repo-root ../DemoGame\n");

        var violations = RepositoryPolicy.FindGameRepositoryStandardViolations(workspace.Root);

        Assert.IsEmpty(violations);
    }

    /// <summary>Reports missing standard files, unpinned CI actions, skipped tests, and honors explicit opt-out.</summary>
    [TestMethod]
    public void FindGameRepositoryStandardViolationsReportsDriftAndHonorsOptOut()
    {
        using var workspace = TempWorkspace.Create();
        GitRepositoryFixture.Initialize(workspace.Root);
        WriteMinimalDesktopGame(workspace);
        workspace.Write("tests/DemoGame.Test/DemoGame.Test.csproj", "<Project />");
        workspace.Write(".github/workflows/ci.yml", "uses: actions/checkout@v7\n");

        var violations = RepositoryPolicy.FindGameRepositoryStandardViolations(workspace.Root);

        Assert.IsTrue(violations.Any(value => value.Contains(".gitattributes", StringComparison.Ordinal)));
        Assert.IsTrue(violations.Any(value => value.Contains("40-character commit SHA", StringComparison.Ordinal)));
        Assert.IsTrue(violations.Any(value => value.Contains("dotnet test", StringComparison.Ordinal)));

        workspace.Write("Directory.Build.props", "<Project><PropertyGroup><AlvorRepositoryPolicy>false</AlvorRepositoryPolicy></PropertyGroup></Project>");
        Assert.IsEmpty(RepositoryPolicy.FindGameRepositoryStandardViolations(workspace.Root));
    }

    /// <summary>Rejects disallowed shell and Python scripts while permitting AlvorKit's FFmpeg build script and templates.</summary>
    [TestMethod]
    public void FindDisallowedScriptFilesEnforcesScriptPolicy()
    {
        using var workspace = TempWorkspace.Create();
        workspace.Write("AlvorKit.Packages.props", "<Project />");
        workspace.Write("native/ffmpeg/build-ffmpeg.sh", "#!/usr/bin/env bash\n");
        workspace.Write("res/templates/native-build/windows/cmake.ps1.tmpl", "# template\n");
        workspace.Write("scripts/bad.ps1", "Write-Host hi\n");
        workspace.Write("tools/helper.py", "print('hi')\n");
        workspace.Write("scripts/launch.vbs", "WScript.Echo 1\n");

        var violations = RepositoryPolicy.FindDisallowedScriptFiles(workspace.Root);

        CollectionAssert.AreEqual(
            new[] { "scripts/bad.ps1", "scripts/launch.vbs", "tools/helper.py" },
            violations.ToArray());
    }

    /// <summary>Accepts a compliant React 19 + strict TypeScript + Vite web project and flags missing strictness or oversized files.</summary>
    [TestMethod]
    public void FindWebProjectViolationsValidatesWebStandard()
    {
        using var workspace = TempWorkspace.Create();
        workspace.Write(
            "web/Bridge/package.json",
            """
            {
              "name": "bridge-ui",
              "scripts": {
                "typecheck": "tsc --noEmit",
                "build": "vite build",
                "format:check": "prettier --check src",
                "check": "npm run typecheck && npm run build && npm run format:check"
              },
              "dependencies": { "react": "^19.0.0" },
              "devDependencies": { "vite": "^6.0.0", "typescript": "^5.8.0", "prettier": "^3.5.0" }
            }
            """);
        workspace.Write(
            "web/Bridge/tsconfig.json",
            """{ "compilerOptions": { "strict": true, "noUncheckedIndexedAccess": true } }""");
        workspace.Write("web/Bridge/src/App.tsx", "export function App() { return null; }\n");

        Assert.IsEmpty(RepositoryPolicy.FindWebProjectViolations(workspace.Root));

        workspace.Write("web/Bridge/tsconfig.json", """{ "compilerOptions": { "strict": true } }""");
        workspace.Write("web/Bridge/src/Big.tsx", string.Join('\n', Enumerable.Repeat("// line", 260)));

        var violations = RepositoryPolicy.FindWebProjectViolations(workspace.Root);

        Assert.IsTrue(violations.Any(v => v.Contains("noUncheckedIndexedAccess", StringComparison.Ordinal)));
        Assert.IsTrue(violations.Any(v => v.Contains("exceeds the 250-line", StringComparison.Ordinal)));
    }

    private static void WriteMinimalDesktopGame(TempWorkspace workspace) =>
        workspace.Write(
            "src/DemoGame/DemoGame.csproj",
            "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><OutputType>WinExe</OutputType></PropertyGroup>"
            + "<ItemGroup><ProjectReference Include=\"$(AlvorKitRoot)src\\AlvorKit.Engine.Loop\\AlvorKit.Engine.Loop.csproj\" /></ItemGroup></Project>");

}
