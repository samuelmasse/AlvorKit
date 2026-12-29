namespace AlvorKit;

/// <summary>
/// Enforces machine-portability invariants: bans hardcoded absolute paths, raw <c>My Games</c> paths,
/// raw environment reads in game runtime code, and hand-rolled CLI argument parsing.
/// </summary>
internal static class PortabilityPolicy
{
    private const string PathAllowMarker = "portable-path-allow:";
    private const string EnvAllowMarker = "portable-env-allow:";
    private const string CliAllowMarker = "portable-cli-allow:";

    private static readonly HashSet<string> CodeExtensions =
    [
        with(StringComparer.OrdinalIgnoreCase),
        ".cs", ".tmpl", ".c", ".cc", ".cpp", ".h", ".hpp", ".java",
        ".json", ".toml", ".yml", ".yaml", ".props", ".targets", ".csproj", ".cmake", ".properties",
    ];
    private static readonly Regex DrivePathRegex = new(
        @"(?<![A-Za-z0-9_])[A-Za-z]:[/\\](?![/\\])",
        RegexOptions.Compiled);
    private static readonly Regex UncPathRegex = new(
        @"(?<![A-Za-z0-9_\\.:)])(?:\\\\\\\\[A-Za-z0-9_.-]+\\\\|\\\\[A-Za-z0-9_.-]+\\(?!\\))[A-Za-z0-9_.$ -]+",
        RegexOptions.Compiled);
    private static readonly Regex UnixHomeRegex = new(
        @"/(?:home|Users)/(?!<)[A-Za-z0-9_.-]+/",
        RegexOptions.Compiled);
    private static readonly Regex DocDrivePathRegex = new(
        @"(?<![A-Za-z0-9_])[D-Zd-z]:[/\\]",
        RegexOptions.Compiled);
    private static readonly Regex DocWindowsUserRegex = new(
        @"[A-Za-z]:[/\\]Users[/\\](?!<)[A-Za-z0-9_.-]+",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex StringLiteralRegex = new(
        @"""(?:\\.|[^""\\])*""",
        RegexOptions.Compiled);
    private static readonly Regex ManualCliRegex = new(
        @"\bEnvironment\.GetCommandLineArgs\s*\("
        + @"|\bArray\.(?:IndexOf|Exists|Find|FindIndex)\s*\(\s*args\b"
        + @"|\bargs\s*\[[^\]]+\]\s*(?:(?:==|!=)\s*""--|is\b[^;\r\n]*""--|\.(?:Equals|StartsWith)\s*\(\s*""--)"
        + @"|\barg\s*(?:(?:==|!=)\s*""--|is\b[^;\r\n]*""--|\.(?:Equals|StartsWith)\s*\(\s*""--)"
        + @"|\bargs\.Contains\s*\(\s*""--"
        + @"|\bargs\s+is\s*\[[^\]]*""--"
        + @"|\bswitch\s*\(\s*(?:args\s*\[[^\]]+\]|arg)\s*\)",
        RegexOptions.Compiled);

    /// <summary>Returns machine-portability violations across <paramref name="files"/> in <paramref name="repoRoot"/>.</summary>
    internal static IReadOnlyList<string> FindViolations(string repoRoot, IEnumerable<string> files)
    {
        var isAlvorKit = File.Exists(Path.Combine(repoRoot, "AlvorKit.Packages.props"));
        var violations = new List<string>();

        foreach (var relative in files)
        {
            if (IsSkippedPath(relative))
                continue;

            var fullPath = Path.Combine(repoRoot, relative.Replace('/', Path.DirectorySeparatorChar));

            if (!File.Exists(fullPath))
                continue;

            var ext = Path.GetExtension(relative);

            if (string.Equals(ext, ".md", StringComparison.OrdinalIgnoreCase))
            {
                CheckMarkdown(relative, fullPath, violations);
                continue;
            }

            if (!IsCodeOrConfigFile(relative, ext))
                continue;

            CheckCodeOrConfig(relative, fullPath, isAlvorKit, violations);
        }

        violations.Sort(StringComparer.Ordinal);
        return violations;
    }

    private static void CheckMarkdown(string relative, string fullPath, List<string> violations)
    {
        var lines = File.ReadAllLines(fullPath);

        for (var i = 0; i < lines.Length; i++)
        {
            var line = lines[i];

            if (HasAllowMarker(lines, i, PathAllowMarker))
                continue;

            if (UnixHomeRegex.IsMatch(line) || DocWindowsUserRegex.IsMatch(line) || DocDrivePathRegex.IsMatch(line))
                violations.Add($"{relative}({i + 1}): literal machine-specific path in documentation.");
        }
    }

    private static void CheckCodeOrConfig(string relative, string fullPath, bool isAlvorKit, List<string> violations)
    {
        var lines = File.ReadAllLines(fullPath);
        var isCSharp = relative.EndsWith(".cs", StringComparison.OrdinalIgnoreCase);
        var isGameSrc = !isAlvorKit && relative.StartsWith("src/", StringComparison.OrdinalIgnoreCase);
        var checkManualCli = isCSharp && IsCliCheckedPath(relative);

        for (var i = 0; i < lines.Length; i++)
        {
            var line = lines[i];
            var trimmed = line.TrimStart();

            if (!HasAllowMarker(lines, i, PathAllowMarker) && HasForbiddenPath(line, trimmed, isCSharp))
            {
                violations.Add($"{relative}({i + 1}): hardcoded absolute path is forbidden "
                    + "(use GameUserPaths, SteamLibraryLocator, or ConfigBuilder; "
                    + "add '// portable-path-allow: <reason>' only for domain constants).");
            }

            if (checkManualCli && !IsCommentLine(trimmed) && !HasAllowMarker(lines, i, CliAllowMarker)
                && ManualCliRegex.IsMatch(line))
            {
                violations.Add($"{relative}({i + 1}): hand-rolled CLI argument parsing is forbidden "
                    + "(use AlvorKit.Config ConfigBuilder/BindCommand or System.CommandLine; "
                    + "add '// portable-cli-allow: <reason>' only for intentional passthrough splitters).");
            }

            if (isGameSrc && isCSharp && !IsCommentLine(trimmed))
            {
                if (line.Contains("\"My Games\"", StringComparison.Ordinal) && !HasAllowMarker(lines, i, PathAllowMarker))
                {
                    violations.Add($"{relative}({i + 1}): raw \"My Games\" path concatenation is forbidden; "
                        + "inject GameUserPaths instead.");
                }

                if (line.Contains("Environment.GetEnvironmentVariable", StringComparison.Ordinal)
                    && !HasAllowMarker(lines, i, EnvAllowMarker))
                {
                    violations.Add($"{relative}({i + 1}): raw Environment.GetEnvironmentVariable in game src/ is forbidden; "
                        + "bind via ConfigBuilder/AlvorKit.Config instead.");
                }
            }
        }
    }

    private static bool HasForbiddenPath(string line, string trimmed, bool isCSharp)
    {
        if (isCSharp && IsCommentLine(trimmed))
            return false;

        var inspection = isCSharp ? ExtractStringLiterals(line) : line;

        if (string.IsNullOrEmpty(inspection))
            return false;

        if (UnixHomeRegex.IsMatch(inspection))
            return true;

        if (DrivePathRegex.IsMatch(inspection) && !IsUrlSchemeFalsePositive(inspection))
            return true;

        if (UncPathRegex.IsMatch(inspection) && !IsDeviceOrRegexUnc(inspection))
            return true;

        return false;
    }

    private static string ExtractStringLiterals(string line)
    {
        if (!line.Contains('"'))
            return string.Empty;

        var sb = new StringBuilder();

        foreach (Match match in StringLiteralRegex.Matches(line))
            sb.Append(match.Value).Append(' ');

        return sb.ToString();
    }

    private static bool IsUrlSchemeFalsePositive(string text)
    {
        var stripped = Regex.Replace(text, @"[A-Za-z][A-Za-z0-9+.-]*://", string.Empty);
        return !DrivePathRegex.IsMatch(stripped);
    }

    private static bool IsDeviceOrRegexUnc(string text)
    {
        var stripped = text.Replace(@"\\\\?\\", string.Empty, StringComparison.Ordinal)
            .Replace(@"\\\\.\\", string.Empty, StringComparison.Ordinal)
            .Replace(@"\\?\", string.Empty, StringComparison.Ordinal)
            .Replace(@"\\.\", string.Empty, StringComparison.Ordinal);
        return !UncPathRegex.IsMatch(stripped);
    }

    private static bool IsCliCheckedPath(string relative)
    {
        if (!relative.StartsWith("src/", StringComparison.OrdinalIgnoreCase)
            && !relative.StartsWith("scripts/", StringComparison.OrdinalIgnoreCase))
            return false;

        if (relative.StartsWith("src/AlvorKit.Config/", StringComparison.OrdinalIgnoreCase)
            || relative.StartsWith("scripts/AlvorKit.Script.Build/", StringComparison.OrdinalIgnoreCase)
            || relative.StartsWith("scripts/AlvorKit.Script.Lint/", StringComparison.OrdinalIgnoreCase))
            return false;

        return true;
    }

    private static bool HasAllowMarker(string[] lines, int index, string marker)
    {
        if (lines[index].Contains(marker, StringComparison.Ordinal))
            return true;

        return index > 0 && lines[index - 1].Contains(marker, StringComparison.Ordinal);
    }

    private static bool IsCommentLine(string trimmed) =>
        trimmed.StartsWith("//", StringComparison.Ordinal)
        || trimmed.StartsWith("/*", StringComparison.Ordinal)
        || trimmed.StartsWith("*", StringComparison.Ordinal);

    private static bool IsCodeOrConfigFile(string relative, string ext) =>
        CodeExtensions.Contains(ext)
        || string.Equals(Path.GetFileName(relative), "CMakeLists.txt", StringComparison.OrdinalIgnoreCase);

    private static bool IsSkippedPath(string relative) =>
        relative.Contains("/.git/", StringComparison.OrdinalIgnoreCase)
        || relative.StartsWith("native/", StringComparison.OrdinalIgnoreCase)
        && relative.Contains("/third_party/", StringComparison.OrdinalIgnoreCase);
}
