namespace AlvorKit;

/// <summary>Loads, validates, and saves incremental shader build cache state.</summary>
internal static class ShaderBuildCache
{
    internal const int CacheVersion = 1;
    internal const string CacheFileName = "cache.json";

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    /// <summary>Loads the persisted cache document from <paramref name="outputDirectory"/>, or returns an empty map.</summary>
    internal static Dictionary<string, ShaderCacheEntry> Load(string outputDirectory)
    {
        var path = Path.Combine(outputDirectory, CacheFileName);
        var entries = new Dictionary<string, ShaderCacheEntry>(StringComparer.OrdinalIgnoreCase);

        if (!File.Exists(path))
            return entries;

        try
        {
            var doc = JsonSerializer.Deserialize<ShaderCacheDocument>(File.ReadAllText(path), JsonOptions);

            if (doc == null || doc.Version != CacheVersion || doc.Entries == null)
                return entries;

            foreach (var entry in doc.Entries)
                entries[entry.SourcePath] = entry;
        }
        catch (JsonException)
        {
            return entries;
        }

        return entries;
    }

    /// <summary>Saves the current cache entries to <paramref name="outputDirectory"/> when content changes.</summary>
    internal static string Save(string outputDirectory, IReadOnlyDictionary<string, ShaderCacheEntry> entries)
    {
        var path = Path.Combine(outputDirectory, CacheFileName);
        var ordered = entries.Values.OrderBy(static e => e.SourcePath, StringComparer.OrdinalIgnoreCase).ToArray();
        var json = JsonSerializer.Serialize(new ShaderCacheDocument(CacheVersion, ordered), JsonOptions);
        WriteIfDifferent(path, json);
        return path;
    }

    /// <summary>Returns whether <paramref name="cached"/> is still fresh for <paramref name="specKey"/> and all dependencies.</summary>
    internal static bool IsFresh(
        ShaderCacheEntry cached,
        string specKey,
        string outputDirectory)
    {
        if (!string.Equals(cached.SpecKey, specKey, StringComparison.Ordinal))
            return false;

        if (cached.Dependencies.Count == 0)
            return false;

        foreach (var dep in cached.Dependencies)
        {
            var info = new FileInfo(dep.Path);

            if (!info.Exists || info.Length != dep.Length || info.LastWriteTimeUtc.Ticks != dep.LastWriteUtcTicks)
                return false;
        }

        foreach (var output in cached.Outputs)
        {
            var fullOutput = Path.Combine(outputDirectory, output.RelativeOutputPath.Replace('/', Path.DirectorySeparatorChar));

            if (!File.Exists(fullOutput))
                return false;
        }

        return true;
    }

    /// <summary>Captures current filesystem stamps for every dependency path.</summary>
    internal static ShaderDependencyStamp[] StampDependencies(IReadOnlyList<string> dependencyFiles)
    {
        var stamps = new ShaderDependencyStamp[dependencyFiles.Count];

        for (var i = 0; i < dependencyFiles.Count; i++)
        {
            var info = new FileInfo(dependencyFiles[i]);
            stamps[i] = new(info.FullName, info.Exists ? info.Length : -1, info.Exists ? info.LastWriteTimeUtc.Ticks : 0);
        }

        return stamps;
    }

    /// <summary>Writes UTF-8 text to <paramref name="path"/> only when the file does not already match <paramref name="content"/>.</summary>
    internal static void WriteIfDifferent(string path, string content)
    {
        var dir = Path.GetDirectoryName(path);

        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        if (File.Exists(path) && string.Equals(File.ReadAllText(path), content, StringComparison.Ordinal))
            return;

        File.WriteAllText(path, content, Encoding.UTF8);
    }
}
