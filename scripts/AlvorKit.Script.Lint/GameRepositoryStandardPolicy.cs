namespace AlvorKit;

/// <summary>Validates standard repository structure, config files, and CI workflow invariants for desktop AlvorKit games.</summary>
internal static class GameRepositoryStandardPolicy
{
    private static readonly string[] RequiredRootFiles =
    [
        ".editorconfig",
        ".gitattributes",
        ".gitignore",
        "AGENTS.md",
        "Directory.Build.props",
        "README.md",
        "global.json",
    ];

    private static readonly (string Label, string[] Accepted)[] RequiredGitignoreEntries =
    [
        ("bin/", ["bin", "bin/", "/bin", "/bin/"]),
        ("obj/", ["obj", "obj/", "/obj", "/obj/"]),
        ("out/", ["out", "out/", "/out", "/out/"]),
        ("dist/", ["dist", "dist/", "/dist", "/dist/"]),
        ("tmp/", ["tmp", "tmp/", "/tmp", "/tmp/"]),
        (".vs/", [".vs", ".vs/", "/.vs", "/.vs/"]),
        (".vscode/", [".vscode", ".vscode/", "/.vscode", "/.vscode/"]),
        ("/*.slnx", ["*.slnx", "/*.slnx"]),
        ("/*.code-workspace", ["*.code-workspace", "/*.code-workspace"]),
    ];

    /// <summary>Returns repository standardization violations for desktop AlvorKit games, or empty when exempt or opted out.</summary>
    internal static IReadOnlyList<string> FindViolations(string repoRoot)
    {
        var root = Path.GetFullPath(repoRoot);

        if (File.Exists(Path.Combine(root, ProjectRoot.MarkerFileName)))
            return [];

        if (!Directory.Exists(Path.Combine(root, ".git")) && !File.Exists(Path.Combine(root, ".git")))
            return [];

        var repoNamespace = RepositoryProjects.Namespace(root);

        if (repoNamespace == null)
            return [];

        var releasePath = Path.Combine(root, "src", repoNamespace, $"{repoNamespace}.csproj");

        if (!File.Exists(releasePath))
            return [];

        var releaseDoc = XDocument.Load(releasePath);

        if (!HasProjectReference(releaseDoc, "AlvorKit.Engine.Loop.csproj"))
            return [];

        var rootPropsPath = Path.Combine(root, "Directory.Build.props");
        var rootPropsDoc = File.Exists(rootPropsPath) ? XDocument.Load(rootPropsPath) : null;

        if (IsOptedOut(rootPropsDoc, releaseDoc, "AlvorRepositoryPolicy"))
            return [];

        var violations = new List<string>();
        ValidateRequiredFiles(root, violations);
        ValidateRootProps(rootPropsDoc, violations);
        ValidateAgentsRouter(root, violations);
        ValidateGitignore(root, violations);

        if (!IsOptedOut(rootPropsDoc, releaseDoc, "AlvorCiPolicy"))
            ValidateCiWorkflow(root, repoNamespace, IsOptedOut(rootPropsDoc, releaseDoc, "AlvorPackagePolicy"), violations);

        return violations;
    }

    private static void ValidateRequiredFiles(string root, List<string> violations)
    {
        foreach (var file in RequiredRootFiles)
        {
            if (!File.Exists(Path.Combine(root, file)))
                violations.Add($"{file}: missing required standard repository file.");
        }
    }

    private static void ValidateRootProps(XDocument? rootPropsDoc, List<string> violations)
    {
        if (rootPropsDoc == null)
            return;

        if (!string.Equals(ReadProperty(rootPropsDoc, "InvariantGlobalization"), "true", StringComparison.OrdinalIgnoreCase))
            violations.Add("Directory.Build.props: must set <InvariantGlobalization>true</InvariantGlobalization>.");

        if (!string.Equals(ReadProperty(rootPropsDoc, "SatelliteResourceLanguages"), "en", StringComparison.OrdinalIgnoreCase))
            violations.Add("Directory.Build.props: must set <SatelliteResourceLanguages>en</SatelliteResourceLanguages>.");

        if (!string.Equals(ReadProperty(rootPropsDoc, "TreatWarningsAsErrors"), "true", StringComparison.OrdinalIgnoreCase))
            violations.Add("Directory.Build.props: must set <TreatWarningsAsErrors>true</TreatWarningsAsErrors>.");
    }

    private static void ValidateAgentsRouter(string root, List<string> violations)
    {
        var agentsPath = Path.Combine(root, "AGENTS.md");

        if (!File.Exists(agentsPath))
            return;

        var content = File.ReadAllText(agentsPath);

        if (!content.Contains("GameRepositoryInstructions.md", StringComparison.Ordinal))
            violations.Add("AGENTS.md: must route to ../AlvorKit/docs/GameRepositoryInstructions.md.");
    }

    private static void ValidateGitignore(string root, List<string> violations)
    {
        var path = Path.Combine(root, ".gitignore");

        if (!File.Exists(path))
            return;

        var entries = new HashSet<string>(
            File.ReadAllLines(path)
                .Select(line => line.Trim())
                .Where(line => line.Length > 0 && !line.StartsWith('#')),
            StringComparer.Ordinal);

        foreach (var (label, accepted) in RequiredGitignoreEntries)
        {
            if (!accepted.Any(entries.Contains))
                violations.Add($".gitignore: must ignore '{label}'.");
        }
    }

    private static void ValidateCiWorkflow(string root, string repoNamespace, bool skipPackage, List<string> violations)
    {
        var workflowPath = Path.Combine(root, ".github", "workflows", "ci.yml");

        if (!File.Exists(workflowPath))
        {
            violations.Add(".github/workflows/ci.yml: missing standard CI workflow (or set <AlvorCiPolicy>false</AlvorCiPolicy>).");
            return;
        }

        var content = File.ReadAllText(workflowPath);
        ValidatePinnedActions(content, violations);

        if (!content.Contains("persist-credentials: false", StringComparison.Ordinal))
            violations.Add(".github/workflows/ci.yml: checkout steps must set 'persist-credentials: false'.");

        if (content.Contains("ALVORKIT_DEPLOY_KEY", StringComparison.Ordinal))
            violations.Add(".github/workflows/ci.yml: remove obsolete ALVORKIT_DEPLOY_KEY (AlvorKit is public).");

        if (!content.Contains("AlvorKit.Script.Lint", StringComparison.Ordinal))
            violations.Add(".github/workflows/ci.yml: must run AlvorKit.Script.Lint.");

        if (!content.Contains("GITHUB_TOKEN", StringComparison.Ordinal))
            violations.Add(".github/workflows/ci.yml: pass GITHUB_TOKEN to the Lint step to avoid API rate limits.");

        if (!skipPackage && !content.Contains($"{repoNamespace}.Package", StringComparison.Ordinal))
            violations.Add($".github/workflows/ci.yml: must verify packaging via scripts/{repoNamespace}.Package -- --current --verify.");

        if (HasTestProjects(root) && !content.Contains("dotnet test", StringComparison.Ordinal))
            violations.Add(".github/workflows/ci.yml: repository has test projects under tests/ and must run 'dotnet test'.");
    }

    private static void ValidatePinnedActions(string content, List<string> violations)
    {
        foreach (var rawLine in content.Split('\n'))
        {
            var line = rawLine.Trim();
            var usesIndex = line.IndexOf("uses:", StringComparison.Ordinal);

            if (usesIndex < 0)
                continue;

            var value = line[(usesIndex + 5)..].Trim();
            var commentIndex = value.IndexOf('#');

            if (commentIndex >= 0)
                value = value[..commentIndex].Trim();

            if (!value.StartsWith("actions/checkout@", StringComparison.Ordinal)
                && !value.StartsWith("actions/setup-dotnet@", StringComparison.Ordinal))
                continue;

            var atIndex = value.IndexOf('@');
            var reference = value[(atIndex + 1)..];

            if (!IsCommitSha(reference))
                violations.Add($".github/workflows/ci.yml: action '{value}' must be pinned to a 40-character commit SHA.");
        }
    }

    private static bool IsCommitSha(string value) =>
        value.Length == 40 && value.All(c => c is (>= '0' and <= '9') or (>= 'a' and <= 'f'));

    private static bool HasTestProjects(string root)
    {
        var testsDir = Path.Combine(root, "tests");
        return Directory.Exists(testsDir)
            && Directory.EnumerateFiles(testsDir, "*.csproj", SearchOption.AllDirectories).Any();
    }

    private static bool IsOptedOut(XDocument? rootProps, XDocument releaseDoc, string propertyName) =>
        string.Equals(ReadProperty(releaseDoc, propertyName), "false", StringComparison.OrdinalIgnoreCase)
        || (rootProps != null && string.Equals(ReadProperty(rootProps, propertyName), "false", StringComparison.OrdinalIgnoreCase));

    private static string? ReadProperty(XDocument document, string name) =>
        document.Descendants(name)
            .Where(element => element.Attribute("Condition") == null && element.Parent?.Attribute("Condition") == null)
            .Select(element => element.Value.Trim())
            .LastOrDefault(value => value.Length > 0);

    private static bool HasProjectReference(XDocument document, string fileName) =>
        document.Descendants("ProjectReference")
            .Select(element => element.Attribute("Include")?.Value)
            .Any(path => path != null && path.Replace('\\', '/').EndsWith(fileName, StringComparison.OrdinalIgnoreCase));
}
