namespace AlvorKit;

/// <summary>Creates, updates, reads, and cleans up machine-wide AlvorSense session discovery manifests.</summary>
internal static class AlvorSenseDiscoveryStore
{
    /// <summary>Builds a discovery manifest for a session ready to accept commands.</summary>
    internal static AlvorSenseDiscoveryManifest Create(
        AlvorSenseSessionManifest sessionManifest,
        string sessionDir,
        int? processId,
        DateTimeOffset startedUtc)
    {
        var fullSessionDir = Path.GetFullPath(sessionDir);
        var eventsLogPath = string.IsNullOrWhiteSpace(sessionManifest.EventsLogPath)
            ? Path.GetFullPath(AlvorSensePaths.LiveEvents(fullSessionDir))
            : Path.GetFullPath(sessionManifest.EventsLogPath);
        return new(
            sessionManifest.Id,
            ResolveName(sessionManifest),
            ResolveRepoRoot(sessionManifest.WorkingDirectory),
            fullSessionDir,
            processId,
            startedUtc,
            eventsLogPath,
            null);
    }

    /// <summary>Writes a discovery manifest atomically under the default discovery root.</summary>
    internal static void Save(AlvorSenseDiscoveryManifest manifest) =>
        Save(AlvorSensePaths.DiscoveryRoot(), manifest);

    /// <summary>Writes a discovery manifest atomically under the specified discovery root.</summary>
    internal static void Save(string discoveryRoot, AlvorSenseDiscoveryManifest manifest)
    {
        Directory.CreateDirectory(discoveryRoot);
        var path = AlvorSensePaths.DiscoveryManifest(discoveryRoot, manifest.SessionId);
        var tempPath = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        File.WriteAllText(tempPath, AlvorSenseJson.ToJson(manifest), Encoding.UTF8);
        File.Move(tempPath, path, overwrite: true);
    }

    /// <summary>Loads an existing discovery manifest for a session if present and valid.</summary>
    internal static bool TryLoad(string discoveryRoot, string sessionId, out AlvorSenseDiscoveryManifest? manifest)
    {
        var path = AlvorSensePaths.DiscoveryManifest(discoveryRoot, sessionId);

        if (!File.Exists(path))
        {
            manifest = null;
            return false;
        }

        try
        {
            manifest = AlvorSenseJson.Load<AlvorSenseDiscoveryManifest>(path);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException)
        {
            manifest = null;
            return false;
        }
    }

    /// <summary>Updates <c>latestScreenshotPath</c> on the default discovery manifest when present.</summary>
    internal static bool TryUpdateLatestScreenshot(string sessionId, string screenshotPath) =>
        TryUpdateLatestScreenshot(AlvorSensePaths.DiscoveryRoot(), sessionId, screenshotPath);

    /// <summary>Updates <c>latestScreenshotPath</c> on an existing discovery manifest when present.</summary>
    internal static bool TryUpdateLatestScreenshot(string discoveryRoot, string sessionId, string screenshotPath)
    {
        if (string.IsNullOrWhiteSpace(screenshotPath))
            return false;

        if (!TryLoad(discoveryRoot, sessionId, out var manifest) || manifest == null)
            return false;

        Save(discoveryRoot, manifest with { LatestScreenshotPath = screenshotPath });
        return true;
    }

    /// <summary>Removes the discovery manifest for a session under the default discovery root.</summary>
    internal static void Remove(string sessionId) =>
        Remove(AlvorSensePaths.DiscoveryRoot(), sessionId);

    /// <summary>Removes the discovery manifest for a session under the specified discovery root.</summary>
    internal static void Remove(string discoveryRoot, string sessionId)
    {
        var path = AlvorSensePaths.DiscoveryManifest(discoveryRoot, sessionId);

        if (!File.Exists(path))
            return;

        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }

    /// <summary>Removes discovery manifests whose recorded host process id is no longer alive.</summary>
    internal static int PruneDead() => PruneDead(AlvorSensePaths.DiscoveryRoot());

    /// <summary>Removes discovery manifests under <paramref name="discoveryRoot" /> whose host process id is dead.</summary>
    internal static int PruneDead(string discoveryRoot)
    {
        if (!Directory.Exists(discoveryRoot))
            return 0;

        var removed = 0;

        foreach (var path in Directory.GetFiles(discoveryRoot, "*.json"))
        {
            AlvorSenseDiscoveryManifest? manifest;

            try
            {
                manifest = AlvorSenseJson.Load<AlvorSenseDiscoveryManifest>(path);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException)
            {
                continue;
            }

            if (manifest.ProcessId is not { } pid || IsProcessAlive(pid))
                continue;

            try
            {
                File.Delete(path);
                removed++;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
            }
        }

        return removed;
    }

    /// <summary>Checks whether a host process id is currently running.</summary>
    internal static bool IsProcessAlive(int processId)
    {
        if (processId <= 0)
            return false;

        try
        {
            using var process = Process.GetProcessById(processId);
            return !process.HasExited;
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            return false;
        }
    }

    /// <summary>Derives a concise display name from the launched target project or assembly.</summary>
    internal static string ResolveName(AlvorSenseSessionManifest manifest)
    {
        var target = manifest.EditableProject ?? manifest.Project ?? manifest.Assembly;

        if (string.IsNullOrWhiteSpace(target))
            return manifest.Id;

        var fileName = Path.GetFileNameWithoutExtension(target);
        return string.IsNullOrWhiteSpace(fileName) ? manifest.Id : fileName;
    }

    /// <summary>Finds the enclosing Git repository root for <paramref name="workingDirectory" />, or returns its full path.</summary>
    internal static string ResolveRepoRoot(string workingDirectory)
    {
        var fullPath = Path.GetFullPath(workingDirectory);
        var current = fullPath;

        while (!string.IsNullOrEmpty(current))
        {
            var gitMarker = Path.Combine(current, ".git");

            if (Directory.Exists(gitMarker) || File.Exists(gitMarker))
                return current;

            var parent = Path.GetDirectoryName(current);

            if (string.IsNullOrEmpty(parent) || parent == current)
                break;

            current = parent;
        }

        return fullPath;
    }
}
