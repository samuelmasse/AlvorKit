namespace AlvorKit;

/// <summary>Persisted JSON root document for incremental shader compilation state.</summary>
internal record ShaderCacheDocument(int Version, IReadOnlyList<ShaderCacheEntry> Entries);
