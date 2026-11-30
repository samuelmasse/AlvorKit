namespace AlvorKit;

/// <summary>Validated build specification for one Slang shader input file.</summary>
internal record ShaderBuildEntry(
    string SourcePath,
    string LogicalStem,
    IReadOnlyList<ShaderTarget> Targets,
    ShaderDeliveryMode Delivery)
{
    /// <summary>Returns a deterministic cache key capturing the entry's logical path, targets, delivery mode, and search paths.</summary>
    internal string BuildSpecKey(IReadOnlyList<string> includePaths)
    {
        var targetsKey = string.Join(',', Targets.Select(static t => t.ToString()));
        var includesKey = string.Join(';', includePaths);
        return $"{LogicalStem}|{targetsKey}|{Delivery}|{includesKey}";
    }
}
