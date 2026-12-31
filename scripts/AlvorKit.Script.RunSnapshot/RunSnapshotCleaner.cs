namespace AlvorKit;

/// <summary>Sweeps superseded run-snapshot directories without failing on locked active processes.</summary>
internal static class RunSnapshotCleaner
{
    private static readonly TimeSpan StaleStageAge = TimeSpan.FromMinutes(5);

    /// <summary>Deletes unlocked snapshots for <paramref name="configuration"/> except <paramref name="keepName"/>.</summary>
    internal static void SweepObsolete(string parentDir, string configuration, string keepName)
    {
        if (!Directory.Exists(parentDir))
            return;

        var prefix = $"{configuration}~";
        var nowUtc = DateTime.UtcNow;

        foreach (var dir in Directory.EnumerateDirectories(parentDir))
        {
            var name = Path.GetFileName(dir);

            if (!name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                continue;

            if (string.Equals(name, keepName, StringComparison.OrdinalIgnoreCase))
                continue;

            var isRecentStage = name.Contains(".stage.", StringComparison.OrdinalIgnoreCase);

            if (isRecentStage && nowUtc - Directory.GetLastWriteTimeUtc(dir) < StaleStageAge)
                continue;

            TryDeleteDirectory(dir);
        }
    }

    /// <summary>Best-effort cleans all snapshots, pointer file, and trampoline for one project output directory.</summary>
    internal static void CleanAll(string outDir, string configuration, string assemblyName)
    {
        var fullOutDir = TrimTrailingSeparators(Path.GetFullPath(outDir));
        var parentDir = Path.GetDirectoryName(fullOutDir);

        if (!string.IsNullOrEmpty(parentDir))
            SweepObsolete(parentDir, configuration, string.Empty);

        TryDeleteFile(Path.Combine(fullOutDir, ".current"));
        TryDeleteFile(Path.Combine(fullOutDir, $"{assemblyName}.exe"));
    }

    /// <summary>Best-effort deletes a directory tree, unlinking files in parallel and ignoring active Windows image locks.</summary>
    internal static void TryDeleteDirectory(string path)
    {
        if (!Directory.Exists(path))
            return;

        try
        {
            var files = Directory.GetFiles(path, "*", SearchOption.AllDirectories);

            if (files.Length >= 32)
                Parallel.ForEach(files, TryDeleteFile);

            Directory.Delete(path, true);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path))
                File.Delete(path);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    internal static string TrimTrailingSeparators(string path) =>
        path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
}
