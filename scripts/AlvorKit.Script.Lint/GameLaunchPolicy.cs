namespace AlvorKit;

/// <summary>Validates standard release, <c>.Dev</c> + AlvorBridge, and icon-target wiring for desktop AlvorKit games.</summary>
internal static class GameLaunchPolicy
{
    /// <summary>Returns policy violations for desktop AlvorKit game repositories, or empty for non-game checkouts.</summary>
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

        var releaseRelative = $"src/{repoNamespace}/{repoNamespace}.csproj";
        var releasePath = Path.Combine(root, "src", repoNamespace, $"{repoNamespace}.csproj");

        if (!File.Exists(releasePath))
            return [];

        var releaseDoc = XDocument.Load(releasePath);

        if (!HasProjectReference(releaseDoc, "AlvorKit.Engine.Loop.csproj"))
            return [];

        var violations = new List<string>();
        ValidateReleaseProject(releaseRelative, releaseDoc, violations);
        ValidateDevProject(root, repoNamespace, violations);
        ValidateIconTargets(root, violations);
        return violations;
    }

    /// <summary>Verifies the release executable uses <c>WinExe</c> and excludes AlvorBridge.</summary>
    private static void ValidateReleaseProject(string relativePath, XDocument document, List<string> violations)
    {
        var outputType = ReadProperty(document, "OutputType");

        if (!string.Equals(outputType, "WinExe", StringComparison.OrdinalIgnoreCase))
            violations.Add($"{relativePath}: release game project must set <OutputType>WinExe</OutputType>.");

        if (HasProjectReference(document, "AlvorKit.Engine.Bridge.csproj")
            || HasProjectReference(document, "AlvorKit.Bridge.csproj"))
            violations.Add($"{relativePath}: release game project must not reference AlvorBridge.");
    }

    /// <summary>Verifies the sibling <c>scripts/&lt;Game&gt;.Dev</c> project exists as a startup console app with AlvorBridge.</summary>
    private static void ValidateDevProject(string root, string repoNamespace, List<string> violations)
    {
        var devName = $"{repoNamespace}.Dev";
        var devRelative = $"scripts/{devName}/{devName}.csproj";
        var devPath = Path.Combine(root, "scripts", devName, $"{devName}.csproj");

        if (!File.Exists(devPath))
        {
            violations.Add($"{devRelative}: missing required development launcher project.");
            return;
        }

        var devDoc = XDocument.Load(devPath);
        var outputType = ResolveScriptsOutputType(root, devDoc);

        if (!string.Equals(outputType, "Exe", StringComparison.OrdinalIgnoreCase))
            violations.Add($"{devRelative}: development launcher must compile with <OutputType>Exe</OutputType>.");

        var startup = ReadProperty(devDoc, "WorkspaceStartup");

        if (!string.Equals(startup, "true", StringComparison.OrdinalIgnoreCase))
            violations.Add($"{devRelative}: development launcher must set <WorkspaceStartup>true</WorkspaceStartup>.");

        if (!HasProjectReference(devDoc, "AlvorKit.Engine.Bridge.csproj"))
            violations.Add($"{devRelative}: development launcher must reference AlvorKit.Engine.Bridge.csproj.");
    }

    /// <summary>Verifies the repository root imports <c>AlvorKit.Icon.targets</c> from <c>Directory.Build.targets</c>.</summary>
    private static void ValidateIconTargets(string root, List<string> violations)
    {
        var targetsPath = Path.Combine(root, "Directory.Build.targets");

        if (!File.Exists(targetsPath))
        {
            violations.Add("Directory.Build.targets: missing root import of AlvorKit.Icon.targets.");
            return;
        }

        var targetsDoc = XDocument.Load(targetsPath);
        var importsIconTargets = targetsDoc.Descendants("Import")
            .Select(element => element.Attribute("Project")?.Value)
            .Any(path => path != null && path.EndsWith("AlvorKit.Icon.targets", StringComparison.OrdinalIgnoreCase));

        if (!importsIconTargets)
            violations.Add("Directory.Build.targets: must import AlvorKit.Icon.targets.");
    }

    /// <summary>Resolves <c>OutputType</c> from the dev project or <c>scripts/Directory.Build.props</c>.</summary>
    private static string? ResolveScriptsOutputType(string root, XDocument devDoc)
    {
        var explicitType = ReadProperty(devDoc, "OutputType");

        if (explicitType != null)
            return explicitType;

        var scriptsProps = Path.Combine(root, "scripts", "Directory.Build.props");

        if (!File.Exists(scriptsProps))
            return null;

        return ReadProperty(XDocument.Load(scriptsProps), "OutputType");
    }

    /// <summary>Returns the trimmed value of the last unconditional property matching <paramref name="name"/>.</summary>
    private static string? ReadProperty(XDocument document, string name) =>
        document.Descendants(name)
            .Where(element => element.Attribute("Condition") == null && element.Parent?.Attribute("Condition") == null)
            .Select(element => element.Value.Trim())
            .LastOrDefault(value => value.Length > 0);

    /// <summary>Returns true when any <c>ProjectReference</c> targets a file ending with <paramref name="fileName"/>.</summary>
    private static bool HasProjectReference(XDocument document, string fileName) =>
        document.Descendants("ProjectReference")
            .Select(element => element.Attribute("Include")?.Value)
            .Any(path => path != null && path.Replace('\\', '/').EndsWith(fileName, StringComparison.OrdinalIgnoreCase));
}
