namespace AlvorKit;

/// <summary>Creates content-addressed immutable run snapshots and atomically updates the active pointer.</summary>
internal static class RunSnapshotCreator
{
    private const string CurrentFileName = ".current";
    private const string CompleteMarkerName = ".complete";

    private static readonly Encoding Utf8NoBom = new UTF8Encoding(false);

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
        var entries = RunSnapshotScanner.ScanEntries(outDir, isExe ? exeName : string.Empty, true);
        var hasAppHost = isExe && !string.IsNullOrWhiteSpace(request.AppHostPath);
        var appHostPath = hasAppHost ? Path.GetFullPath(request.AppHostPath) : string.Empty;
        var hash = RunSnapshotHasher.Compute(request.AssemblyName, entries, appHostPath);
        var snapName = $"{request.Configuration}~{hash}";
        var snapDir = Path.Combine(parentDir, snapName);
        var pointerPath = Path.Combine(outDir, CurrentFileName);

        if (!File.Exists(Path.Combine(snapDir, CompleteMarkerName)))
        {
            var prevSnapDir = TryReadPreviousSnapshotDir(pointerPath, parentDir, snapName);
            MaterializeSnapshot(parentDir, snapName, snapDir, prevSnapDir, entries, appHostPath, exeName);
        }

        UpdatePointer(pointerPath, snapName);

        if (isExe)
            RunSnapshotTrampoline.EnsureInstalled(Path.Combine(outDir, exeName), request.OutputType, request.TrampolineDir);

        RunSnapshotCleaner.SweepObsolete(parentDir, request.Configuration, snapName);
    }

    private static string? TryReadPreviousSnapshotDir(string pointerPath, string parentDir, string targetSnapName)
    {
        if (!File.Exists(pointerPath))
            return null;

        try
        {
            var prevName = File.ReadAllText(pointerPath, Utf8NoBom).Trim();

            if (prevName.Length == 0 || string.Equals(prevName, targetSnapName, StringComparison.OrdinalIgnoreCase))
                return null;

            var prevDir = Path.Combine(parentDir, prevName);
            return File.Exists(Path.Combine(prevDir, CompleteMarkerName)) ? prevDir : null;
        }
        catch (IOException)
        {
            return null;
        }
    }

    private static void MaterializeSnapshot(
        string parentDir,
        string snapName,
        string snapDir,
        string? prevSnapDir,
        IReadOnlyList<SnapshotFileEntry> entries,
        string appHostPath,
        string exeName)
    {
        var stageDir = Path.Combine(parentDir, $"{snapName}.stage.{Environment.ProcessId}.{Guid.NewGuid():N}");
        Directory.CreateDirectory(stageDir);

        try
        {
            var prevMap = BuildPreviousMap(prevSnapDir);
            var createdDirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { stageDir };
            var isWindows = OperatingSystem.IsWindows();

            foreach (var entry in entries)
            {
                var dest = Path.Combine(stageDir, entry.RelativePath);
                var destDir = Path.GetDirectoryName(dest);

                if (!string.IsNullOrEmpty(destDir) && createdDirs.Add(destDir))
                    Directory.CreateDirectory(destDir);

                if (CanReusePrevious(isWindows, prevMap, entry, dest))
                    continue;

                CopySharedRead(entry.FullPath, dest, entry.WriteTicks);
            }

            if (!string.IsNullOrEmpty(appHostPath) && File.Exists(appHostPath))
                CopySharedRead(appHostPath, Path.Combine(stageDir, exeName), File.GetLastWriteTimeUtc(appHostPath).Ticks);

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

    private static bool CanReusePrevious(
        bool isWindows, Dictionary<string, SnapshotFileEntry>? prevMap, SnapshotFileEntry entry, string dest)
    {
        if (!isWindows || prevMap == null || !prevMap.TryGetValue(entry.RelativePath, out var prev))
            return false;

        if (prev.Length != entry.Length || prev.WriteTicks != entry.WriteTicks)
            return false;

        return CreateHardLinkW(dest, prev.FullPath, 0);
    }

    private static Dictionary<string, SnapshotFileEntry>? BuildPreviousMap(string? prevSnapDir)
    {
        if (prevSnapDir == null || !OperatingSystem.IsWindows())
            return null;

        var prevEntries = RunSnapshotScanner.ScanEntries(prevSnapDir, string.Empty, false);
        var map = new Dictionary<string, SnapshotFileEntry>(prevEntries.Count, StringComparer.OrdinalIgnoreCase);

        foreach (var entry in prevEntries)
            map[entry.RelativePath] = entry;

        return map;
    }

    private static void CopySharedRead(string sourcePath, string destinationPath, long writeTicks)
    {
        using (var src = new FileStream(sourcePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
        using (var dst = new FileStream(destinationPath, FileMode.Create, FileAccess.Write, FileShare.None))
            src.CopyTo(dst);

        File.SetLastWriteTimeUtc(destinationPath, new DateTime(writeTicks, DateTimeKind.Utc));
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

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CreateHardLinkW(string lpFileName, string lpExistingFileName, nint lpSecurityAttributes);
}
