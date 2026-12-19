namespace AlvorKit;

/// <summary>Validates React 19 + strict TypeScript + Vite + Prettier web UI projects and locates their outputs.</summary>
internal static class WebProjectPolicy
{
    /// <summary>Maximum allowed line count for authored TypeScript, TSX, and CSS source files under <c>src/</c>.</summary>
    public const int MaxSourceLines = 250;

    private static readonly string[] RequiredPackages = ["react", "vite", "typescript", "prettier"];
    private static readonly string[] RequiredScripts = ["typecheck", "build", "format:check", "check"];
    private static readonly HashSet<string> SourceExtensions = [with(StringComparer.OrdinalIgnoreCase), ".ts", ".tsx", ".css"];
    private static readonly Regex OutDirPattern = new(@"outDir\s*:\s*[""']([^""']+)[""']", RegexOptions.Compiled);

    /// <summary>Returns sorted repository-relative directories containing a web UI <c>package.json</c>.</summary>
    public static IReadOnlyList<string> FindWebProjectDirs(IReadOnlyList<string> repositoryFiles) =>
        repositoryFiles
            .Where(file => string.Equals(Path.GetFileName(file), "package.json", StringComparison.OrdinalIgnoreCase))
            .Select(file =>
            {
                var dir = Path.GetDirectoryName(file);
                return string.IsNullOrEmpty(dir) ? "." : GlobPattern.NormalizePath(dir);
            })
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Order(StringComparer.Ordinal)
            .ToArray();

    /// <summary>Returns policy violations across all discovered web UI projects in <paramref name="repoRoot"/>.</summary>
    public static IReadOnlyList<string> FindViolations(string repoRoot, IReadOnlyList<string> repositoryFiles)
    {
        var violations = new List<string>();

        foreach (var webDir in FindWebProjectDirs(repositoryFiles))
            ValidateProject(repoRoot, webDir, violations);

        return violations.Order(StringComparer.Ordinal).ToArray();
    }

    /// <summary>Returns the committed single-file <c>index.html</c> path emitted by <paramref name="webDir"/>, if any.</summary>
    public static string? FindCommittedBundlePath(string repoRoot, string webDir)
    {
        var projectRoot = Path.GetFullPath(Path.Combine(repoRoot, webDir));
        var viteConfig = Path.Combine(projectRoot, "vite.config.ts");

        if (!File.Exists(viteConfig))
            return null;

        var match = OutDirPattern.Match(File.ReadAllText(viteConfig));

        if (!match.Success)
            return null;

        var outDir = Path.GetFullPath(Path.Combine(projectRoot, match.Groups[1].Value));
        var indexPath = Path.Combine(outDir, "index.html");
        var root = Path.GetFullPath(repoRoot);

        if (!indexPath.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            return null;

        var relative = GlobPattern.NormalizePath(Path.GetRelativePath(root, indexPath));

        if (relative.StartsWith(webDir + "/dist/", StringComparison.OrdinalIgnoreCase))
            return null;

        return File.Exists(indexPath) ? relative : null;
    }

    private static void ValidateProject(string repoRoot, string webDir, List<string> violations)
    {
        var projectRoot = Path.Combine(repoRoot, webDir);
        ValidatePackageJson(webDir, Path.Combine(projectRoot, "package.json"), violations);
        ValidateTsConfig(webDir, Path.Combine(projectRoot, "tsconfig.json"), violations);
        ValidateSourceFileSizes(repoRoot, Path.Combine(projectRoot, "src"), violations);
    }

    private static void ValidatePackageJson(string webDir, string packageJsonPath, List<string> violations)
    {
        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(packageJsonPath));
            var root = document.RootElement;
            var allDeps = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            CollectKeys(root, "dependencies", allDeps);
            CollectKeys(root, "devDependencies", allDeps);

            foreach (var required in RequiredPackages)
            {
                if (!allDeps.Contains(required))
                    violations.Add($"{webDir}/package.json: must depend on '{required}'.");
            }

            var scripts = new HashSet<string>(StringComparer.Ordinal);
            CollectKeys(root, "scripts", scripts);

            foreach (var script in RequiredScripts)
            {
                if (!scripts.Contains(script))
                    violations.Add($"{webDir}/package.json: must define script '{script}'.");
            }
        }
        catch (JsonException ex)
        {
            violations.Add($"{webDir}/package.json: invalid JSON: {ex.Message}");
        }
    }

    private static void ValidateTsConfig(string webDir, string tsConfigPath, List<string> violations)
    {
        if (!File.Exists(tsConfigPath))
        {
            violations.Add($"{webDir}/tsconfig.json: missing TypeScript configuration.");
            return;
        }

        try
        {
            using var document = JsonDocument.Parse(
                File.ReadAllText(tsConfigPath),
                new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });

            if (!document.RootElement.TryGetProperty("compilerOptions", out var options))
            {
                violations.Add($"{webDir}/tsconfig.json: missing compilerOptions.");
                return;
            }

            if (!IsTrue(options, "strict"))
                violations.Add($"{webDir}/tsconfig.json: compilerOptions.strict must be true.");

            if (!IsTrue(options, "noUncheckedIndexedAccess"))
                violations.Add($"{webDir}/tsconfig.json: compilerOptions.noUncheckedIndexedAccess must be true.");
        }
        catch (JsonException ex)
        {
            violations.Add($"{webDir}/tsconfig.json: invalid JSON: {ex.Message}");
        }
    }

    private static void ValidateSourceFileSizes(string repoRoot, string srcDir, List<string> violations)
    {
        if (!Directory.Exists(srcDir))
            return;

        foreach (var file in Directory.EnumerateFiles(srcDir, "*", SearchOption.AllDirectories))
        {
            if (!SourceExtensions.Contains(Path.GetExtension(file)))
                continue;

            var lineCount = File.ReadLines(file).Count();

            if (lineCount <= MaxSourceLines)
                continue;

            var relative = GlobPattern.NormalizePath(Path.GetRelativePath(repoRoot, file));
            violations.Add($"{relative}: {lineCount} lines exceeds the {MaxSourceLines}-line web source limit.");
        }
    }

    private static void CollectKeys(JsonElement parent, string propertyName, HashSet<string> target)
    {
        if (!parent.TryGetProperty(propertyName, out var section) || section.ValueKind != JsonValueKind.Object)
            return;

        foreach (var entry in section.EnumerateObject())
            target.Add(entry.Name);
    }

    private static bool IsTrue(JsonElement obj, string propertyName) =>
        obj.TryGetProperty(propertyName, out var value) && value.ValueKind == JsonValueKind.True;
}
