namespace AlvorKit;

/// <summary>Reads, writes, lists, and cleans up workbench discovery manifests under <c>%LocalAppData%\AlvorKit\Workbench</c>.</summary>
public static class WorkbenchManifestStore
{
    /// <summary>Gets the default per-user directory holding workbench discovery manifests.</summary>
    public static string DefaultDirectory =>
        Path.Join(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AlvorKit", "Workbench");

    /// <summary>Computes the manifest file path for <paramref name="projectPath"/> inside <paramref name="manifestDirectory"/>.</summary>
    public static string ManifestPathFor(string manifestDirectory, string projectPath) =>
        Path.Join(manifestDirectory, WorkbenchBaseFingerprint.HashProjectPath(projectPath) + ".json");

    /// <summary>Atomically writes <paramref name="manifest"/> to <paramref name="manifestPath"/>.</summary>
    public static void Write(string manifestPath, WorkbenchManifest manifest)
    {
        var dir = Path.GetDirectoryName(manifestPath);

        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        var tempPath = manifestPath + ".tmp";
        var json = JsonSerializer.Serialize(manifest, WorkbenchJson.Indented);
        File.WriteAllText(tempPath, json, Encoding.UTF8);
        File.Move(tempPath, manifestPath, true);
    }

    /// <summary>Attempts to read and deserialize a workbench manifest from <paramref name="manifestPath"/>.</summary>
    public static WorkbenchManifest? TryRead(string manifestPath)
    {
        if (!File.Exists(manifestPath))
            return null;

        try
        {
            using var stream = new FileStream(manifestPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            return JsonSerializer.Deserialize<WorkbenchManifest>(stream, WorkbenchJson.Indented);
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>Finds the live workbench manifest for <paramref name="projectPath"/>, removing stale files for exited processes.</summary>
    public static WorkbenchManifest? FindLiveForProject(string manifestDirectory, string projectPath)
    {
        var path = ManifestPathFor(manifestDirectory, projectPath);
        var manifest = TryRead(path);

        if (manifest == null)
            return null;

        if (!IsProcessAlive(manifest.ProcessId))
        {
            Delete(path);
            return null;
        }

        return manifest;
    }

    /// <summary>Lists all live workbench manifests in <paramref name="manifestDirectory"/>, newest first.</summary>
    public static WorkbenchManifest[] ListLive(string manifestDirectory)
    {
        if (!Directory.Exists(manifestDirectory))
            return [];

        List<WorkbenchManifest> live = [];

        foreach (var path in Directory.EnumerateFiles(manifestDirectory, "*.json", SearchOption.TopDirectoryOnly))
        {
            var manifest = TryRead(path);

            if (manifest != null && IsProcessAlive(manifest.ProcessId))
                live.Add(manifest);
        }

        return [.. live.OrderByDescending(static m => m.StartedUtc)];
    }

    /// <summary>Deletes <paramref name="manifestPath"/> if it exists, ignoring transient filesystem races.</summary>
    public static void Delete(string manifestPath)
    {
        try
        {
            if (File.Exists(manifestPath))
                File.Delete(manifestPath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }

    /// <summary>Returns whether OS process <paramref name="processId"/> is currently alive.</summary>
    public static bool IsProcessAlive(int processId)
    {
        if (processId <= 0)
            return false;

        try
        {
            using var proc = Process.GetProcessById(processId);
            return !proc.HasExited;
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            return false;
        }
    }
}
