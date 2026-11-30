namespace AlvorKit;

/// <summary>Parses MSBuild shader specification lines and computes canonical logical output stems.</summary>
internal static class ShaderSpecParser
{
    private static readonly char[] TargetSeparators = [';', ','];

    /// <summary>Parses pipe-delimited shader input lines (<c>FullPath|LogicalPath|Targets|Delivery</c>).</summary>
    internal static IReadOnlyList<ShaderBuildEntry> ParseLines(string projectDirectory, IEnumerable<string> lines)
    {
        var normalizedProjectDir = Path.GetFullPath(projectDirectory);
        var entries = new List<ShaderBuildEntry>();
        var seenSources = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var rawLine in lines)
        {
            if (string.IsNullOrWhiteSpace(rawLine))
                continue;

            var parts = rawLine.Split('|');

            if (parts.Length < 4)
                throw new FormatException($"Malformed AlvorShader spec line: '{rawLine}'.");

            var sourcePath = Path.GetFullPath(parts[0].Trim());

            if (!seenSources.Add(sourcePath))
                continue;

            var logicalStem = ComputeLogicalStem(normalizedProjectDir, sourcePath, parts[1].Trim());
            var targets = ParseTargets(parts[2].Trim(), sourcePath);
            var delivery = ParseDelivery(parts[3].Trim(), sourcePath);
            entries.Add(new(sourcePath, logicalStem, targets, delivery));
        }

        return entries;
    }

    /// <summary>Parses optional search directory lines from an includes file.</summary>
    internal static IReadOnlyList<string> ParseIncludePaths(string? includesFile)
    {
        if (string.IsNullOrWhiteSpace(includesFile) || !File.Exists(includesFile))
            return [];

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var result = new List<string>();

        foreach (var line in File.ReadLines(includesFile))
        {
            var trimmed = line.Trim();

            if (trimmed.Length == 0)
                continue;

            var full = Path.GetFullPath(trimmed);

            if (seen.Add(full))
                result.Add(full);
        }

        return result;
    }

    /// <summary>Computes the forward-slash logical path without extension for <paramref name="sourcePath"/>.</summary>
    internal static string ComputeLogicalStem(string projectDirectory, string sourcePath, string explicitLogicalPath)
    {
        string relative;

        if (!string.IsNullOrWhiteSpace(explicitLogicalPath))
            relative = explicitLogicalPath;
        else
        {
            var computed = Path.GetRelativePath(projectDirectory, sourcePath);
            relative = computed.StartsWith("..", StringComparison.Ordinal) || Path.IsPathRooted(computed)
                ? Path.GetFileName(sourcePath)
                : computed;
        }

        var normalized = relative.Replace('\\', '/').Trim('/');

        if (normalized.EndsWith(".slang", StringComparison.OrdinalIgnoreCase))
            normalized = normalized[..^6];

        if (string.IsNullOrWhiteSpace(normalized))
            throw new FormatException($"Unable to determine logical path for shader '{sourcePath}'.");

        return normalized;
    }

    /// <summary>Parses a semicolon- or comma-delimited list of <see cref="ShaderTarget"/> names.</summary>
    internal static IReadOnlyList<ShaderTarget> ParseTargets(string rawTargets, string sourcePath)
    {
        if (string.IsNullOrWhiteSpace(rawTargets))
        {
            throw new FormatException(
                $"No shader targets specified for '{sourcePath}'. Set <AlvorShaderTargets> or per-item Targets metadata.");
        }

        var targets = new List<ShaderTarget>();
        var seen = new HashSet<ShaderTarget>();

        foreach (var token in rawTargets.Split(TargetSeparators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (!ShaderTargetInfo.TryParse(token, out var parsed))
            {
                throw new FormatException(
                    $"Unknown shader target '{token}' for '{sourcePath}'. Expected SpirV, Metal, Wgsl, Dxil, or Glsl.");
            }

            if (seen.Add(parsed))
                targets.Add(parsed);
        }

        if (targets.Count == 0)
            throw new FormatException($"No shader targets specified for '{sourcePath}'.");

        return targets;
    }

    /// <summary>Parses a delivery mode name (<c>Content</c>, <c>Embedded</c>, or <c>None</c>).</summary>
    internal static ShaderDeliveryMode ParseDelivery(string rawDelivery, string sourcePath)
    {
        if (string.IsNullOrWhiteSpace(rawDelivery))
            return ShaderDeliveryMode.Content;

        return rawDelivery.Trim().ToLowerInvariant() switch
        {
            "content" or "file" => ShaderDeliveryMode.Content,
            "embedded" or "embeddedresource" => ShaderDeliveryMode.Embedded,
            "none" => ShaderDeliveryMode.None,
            _ => throw new FormatException(
                $"Unknown shader delivery mode '{rawDelivery}' for '{sourcePath}'. Expected Content, Embedded, or None."),
        };
    }
}
