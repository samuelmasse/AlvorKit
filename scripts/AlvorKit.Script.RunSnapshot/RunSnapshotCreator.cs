namespace AlvorKit;

/// <summary>Creates content-addressed immutable run snapshots and atomically updates the active pointer.</summary>
internal static class RunSnapshotCreator
{
    private const string CurrentFileName = ".current";
    private const string CompleteMarkerName = ".complete";

    private static readonly Encoding Utf8NoBom = new UTF8Encoding(false);
    private static readonly HashSet<string> ExcludedTopDirs =
    [
        with(StringComparer.OrdinalIgnoreCase),
        ".daemon", "Cache", "Data", "Logs", "Saves", "World",
    ];
    private static readonly HashSet<string> ExcludedRootFiles =
    [
        with(StringComparer.OrdinalIgnoreCase),
        "Config.toml", "Server.toml",
    ];

    /// <summary>Creates or reuses the snapshot matching <paramref name="request"/> and cleans obsolete snapshots.</summary>
    internal static void Create(RunSnapshotRequest request)
    {
        var outDir = RunSnapshotCleaner.TrimTrailingSeparators(Path.GetFullPath(request.OutDir));

        if (!Directory.Exists(outDir))
            return;

        var parentDir = Path.GetDirectoryName(outDir);

        if (string.IsNullOrEmpty(parentDir))
            return;

        var isExe = string.Equals(request.Mode, "exe", StringComparison.OrdinalIgnoreCase);
        var exeName = $"{request.AssemblyName}.exe";
        var relativeFiles = CollectRelativeFiles(outDir, isExe ? exeName : string.Empty);
        var appHostPath = isExe && !string.IsNullOrWhiteSpace(request.AppHostPath) ? Path.GetFullPath(request.AppHostPath) : string.Empty;
        var hash = RunSnapshotHasher.Compute(outDir, request.AssemblyName, relativeFiles, appHostPath);
        var snapName = $"{request.Configuration}~{hash}";
        var snapDir = Path.Combine(parentDir, snapName);

        if (!File.Exists(Path.Combine(snapDir, CompleteMarkerName)))
            MaterializeSnapshot(outDir, parentDir, snapName, snapDir, relativeFiles, appHostPath, exeName);

        UpdatePointer(Path.Combine(outDir, CurrentFileName), snapName);

        if (isExe)
            RunSnapshotTrampoline.EnsureInstalled(Path.Combine(outDir, exeName), request.OutputType, request.TrampolineDir);

        RunSnapshotCleaner.SweepObsolete(parentDir, request.Configuration, snapName);
    }

    private static List<string> CollectRelativeFiles(string outDir, string excludedRootExe)
    {
        var files = new List<string>();

        foreach (var file in Directory.EnumerateFiles(outDir, "*", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(outDir, file);

            if (ShouldExclude(relative, excludedRootExe))
                continue;

            files.Add(relative);
        }

        files.Sort(StringComparer.OrdinalIgnoreCase);
        return files;
    }

    private static bool ShouldExclude(string relative, string excludedRootExe)
    {
        if (relative.EndsWith(".lock", StringComparison.OrdinalIgnoreCase))
            return true;

        var sep = relative.IndexOfAny([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar]);

        if (sep >= 0)
        {
            var topDir = relative[..sep];
            return ExcludedTopDirs.Contains(topDir);
        }

        if (ExcludedRootFiles.Contains(relative))
            return true;

        if (string.Equals(relative, CurrentFileName, StringComparison.OrdinalIgnoreCase)
            || relative.StartsWith(".current.", StringComparison.OrdinalIgnoreCase))
            return true;

        if (!string.IsNullOrEmpty(excludedRootExe)
            && (string.Equals(relative, excludedRootExe, StringComparison.OrdinalIgnoreCase)
                || relative.StartsWith($"{excludedRootExe}.", StringComparison.OrdinalIgnoreCase)))
            return true;

        return false;
    }

    private static void MaterializeSnapshot(
        string outDir,
        string parentDir,
        string snapName,
        string snapDir,
        IReadOnlyList<string> relativeFiles,
        string appHostPath,
        string exeName)
    {
        var stageDir = Path.Combine(parentDir, $"{snapName}.stage.{Environment.ProcessId}.{Guid.NewGuid():N}");
        Directory.CreateDirectory(stageDir);

        try
        {
            foreach (var relative in relativeFiles)
            {
                var dest = Path.Combine(stageDir, relative);
                var destDir = Path.GetDirectoryName(dest);

                if (!string.IsNullOrEmpty(destDir))
                    Directory.CreateDirectory(destDir);

                CopySharedRead(Path.Combine(outDir, relative), dest);
            }

            if (!string.IsNullOrEmpty(appHostPath) && File.Exists(appHostPath))
                CopySharedRead(appHostPath, Path.Combine(stageDir, exeName));

            File.WriteAllText(Path.Combine(stageDir, CompleteMarkerName), snapName, Utf8NoBom);

            try
            {
                Directory.Move(stageDir, snapDir);
            }
            catch (IOException) when (Directory.Exists(snapDir))
            {
                RunSnapshotCleaner.TryDeleteDirectory(stageDir);
            }
        }
        catch
        {
            RunSnapshotCleaner.TryDeleteDirectory(stageDir);
            throw;
        }
    }

    private static void CopySharedRead(string sourcePath, string destinationPath)
    {
        using var src = new FileStream(sourcePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var dst = new FileStream(destinationPath, FileMode.Create, FileAccess.Write, FileShare.None);
        src.CopyTo(dst);
    }

    private static void UpdatePointer(string pointerPath, string snapName)
    {
        if (File.Exists(pointerPath))
        {
            var existing = File.ReadAllText(pointerPath, Utf8NoBom).Trim();

            if (string.Equals(existing, snapName, StringComparison.Ordinal))
                return;
        }

        var tempPath = $"{pointerPath}.{Environment.ProcessId}.{Guid.NewGuid():N}.tmp";

        try
        {
            File.WriteAllText(tempPath, snapName + "\n", Utf8NoBom);
            File.Move(tempPath, pointerPath, true);
        }
        catch
        {
            try
            {
                if (File.Exists(tempPath))
                    File.Delete(tempPath);
            }
            catch (IOException)
            {
            }

            throw;
        }
    }
}
