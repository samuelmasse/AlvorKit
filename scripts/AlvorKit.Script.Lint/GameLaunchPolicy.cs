namespace AlvorKit;

/// <summary>Validates standard release, <c>.Dev</c> + AlvorBridge, packaging scripts, and root build targets for desktop AlvorKit games.</summary>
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
        ValidatePackageProjects(root, repoNamespace, releaseDoc, violations);
        ValidateRootTargets(root, releaseDoc, violations);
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

    /// <summary>Verifies <c>scripts/&lt;Game&gt;.Package</c> and <c>scripts/&lt;Game&gt;.PackageAndRun</c> exist and use <c>AlvorKit.Packaging</c>.</summary>
    private static void ValidatePackageProjects(
        string root,
        string repoNamespace,
        XDocument releaseDoc,
        List<string> violations)
    {
        if (string.Equals(ReadProperty(releaseDoc, "AlvorPackagePolicy"), "false", StringComparison.OrdinalIgnoreCase))
            return;

        ValidatePackageProject(root, $"{repoNamespace}.Package", null, violations);
        ValidatePackageProject(root, $"{repoNamespace}.PackageAndRun", $"{repoNamespace}.Package.csproj", violations);
    }

    private static void ValidatePackageProject(
        string root,
        string projectName,
        string? alternateReferenceFileName,
        List<string> violations)
    {
        var relative = $"scripts/{projectName}/{projectName}.csproj";
        var path = Path.Combine(root, "scripts", projectName, $"{projectName}.csproj");

        if (!File.Exists(path))
        {
            violations.Add($"{relative}: missing required packaging script project.");
            return;
        }

        var doc = XDocument.Load(path);
        var outputType = ResolveScriptsOutputType(root, doc);

        if (!string.Equals(outputType, "Exe", StringComparison.OrdinalIgnoreCase))
            violations.Add($"{relative}: packaging script must compile with <OutputType>Exe</OutputType>.");

        var usesPackaging = HasProjectReference(doc, "AlvorKit.Packaging.csproj")
            || (alternateReferenceFileName != null && HasProjectReference(doc, alternateReferenceFileName));

        if (!usesPackaging)
            violations.Add($"{relative}: packaging script must reference AlvorKit.Packaging.csproj.");
    }

    /// <summary>Verifies the repository root imports <c>AlvorKit.Icon.targets</c> and <c>AlvorKit.Package.targets</c>.</summary>
    private static void ValidateRootTargets(string root, XDocument releaseDoc, List<string> violations)
    {
        var targetsPath = Path.Combine(root, "Directory.Build.targets");

        if (!File.Exists(targetsPath))
        {
            violations.Add("Directory.Build.targets: missing root import of AlvorKit.Icon.targets.");
            return;
        }

        var targetsDoc = XDocument.Load(targetsPath);
        var imports = targetsDoc.Descendants("Import")
            .Select(element => element.Attribute("Project")?.Value)
            .Where(path => path != null)
            .ToArray();

        if (!imports.Any(path => path!.EndsWith("AlvorKit.Icon.targets", StringComparison.OrdinalIgnoreCase)))
            violations.Add("Directory.Build.targets: must import AlvorKit.Icon.targets.");

        var skipPackage = string.Equals(ReadProperty(releaseDoc, "AlvorPackagePolicy"), "false", StringComparison.OrdinalIgnoreCase);

        if (!skipPackage && !imports.Any(path => path!.EndsWith("AlvorKit.Package.targets", StringComparison.OrdinalIgnoreCase)))
            violations.Add("Directory.Build.targets: must import AlvorKit.Package.targets.");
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
