namespace AlvorKit;

/// <summary>Cached build metadata for a single compiled Slang shader source file.</summary>
internal record ShaderCacheEntry(
    string SourcePath,
    string SpecKey,
    IReadOnlyList<ShaderDependencyStamp> Dependencies,
    IReadOnlyList<ShaderCachedOutput> Outputs);
