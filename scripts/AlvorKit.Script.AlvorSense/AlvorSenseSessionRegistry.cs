namespace AlvorKit;

/// <summary>Reads persisted AlvorSense session directories for recovery, status checks, and handoffs.</summary>
internal static class AlvorSenseSessionRegistry
{
    /// <summary>Returns summaries for all known session directories, newest first, pruning dead discovery manifests.</summary>
    internal static AlvorSenseSessionInfo[] List() => List(AlvorSensePaths.DiscoveryRoot());

    /// <summary>Returns known session summaries and prunes dead manifests under <paramref name="discoveryRoot" />.</summary>
    internal static AlvorSenseSessionInfo[] List(string discoveryRoot)
    {
        AlvorSenseDiscoveryStore.PruneDead(discoveryRoot);

        if (!Directory.Exists(AlvorSensePaths.Root))
            return [];

        return [.. Directory.GetDirectories(AlvorSensePaths.Root)
            .Select(dir => Read(dir, discoveryRoot))
            .OrderByDescending(static session => session.LastWriteTimeUtc)
            .ThenBy(static session => session.Id, StringComparer.OrdinalIgnoreCase)];
    }

    /// <summary>Returns a summary for one session id, cleaning up its discovery manifest if the host PID is dead.</summary>
    /// <param name="id">Session id to inspect.</param>
    internal static AlvorSenseSessionInfo Get(string id) => Get(id, AlvorSensePaths.DiscoveryRoot());

    /// <summary>Returns a summary for one session id using an explicit discovery manifest root.</summary>
    /// <param name="id">Session id to inspect.</param>
    /// <param name="discoveryRoot">Directory containing global discovery manifests.</param>
    internal static AlvorSenseSessionInfo Get(string id, string discoveryRoot)
    {
        var sessionDir = AlvorSensePaths.SessionDir(id);

        if (!Directory.Exists(sessionDir))
            throw new InvalidOperationException($"Session does not exist: {id}");

        return Read(sessionDir, discoveryRoot);
    }

    /// <summary>Reads one session directory and counts its mailbox files.</summary>
    /// <param name="sessionDir">Directory to inspect.</param>
    /// <param name="discoveryRoot">Directory containing global discovery manifests.</param>
    private static AlvorSenseSessionInfo Read(string sessionDir, string discoveryRoot)
    {
        var id = Path.GetFileName(sessionDir);
        var readyPath = AlvorSensePaths.Ready(sessionDir);
        var processId = ReadProcessId(readyPath);
        var ready = IsReady(readyPath, processId);

        if (!ready && processId != null)
            AlvorSenseDiscoveryStore.Remove(discoveryRoot, id);

        return new(
            id,
            sessionDir,
            ready,
            processId,
            CountFiles(Path.Combine(sessionDir, "requests")),
            CountFiles(Path.Combine(sessionDir, "responses")),
            Directory.GetLastWriteTimeUtc(sessionDir));
    }

    /// <summary>Counts committed JSON files in a mailbox directory.</summary>
    /// <param name="directory">Mailbox directory to inspect.</param>
    private static int CountFiles(string directory) =>
        Directory.Exists(directory) ? Directory.GetFiles(directory, "*.json").Length : 0;

    /// <summary>Reads the optional host process id from the ready marker.</summary>
    /// <param name="readyPath">Ready marker path.</param>
    private static int? ReadProcessId(string readyPath)
    {
        if (!File.Exists(readyPath))
            return null;

        using var document = JsonDocument.Parse(File.ReadAllText(readyPath, Encoding.UTF8));
        return document.RootElement.TryGetProperty("processId", out var processId) && processId.TryGetInt32(out var value) ? value : null;
    }

    /// <summary>Checks whether a ready marker still belongs to a running host process.</summary>
    /// <param name="readyPath">Ready marker path.</param>
    /// <param name="processId">Optional host process id read from the marker.</param>
    private static bool IsReady(string readyPath, int? processId)
    {
        if (!File.Exists(readyPath))
            return false;

        if (processId is not { } id)
            return true;

        return AlvorSenseDiscoveryStore.IsProcessAlive(id);
    }
}
