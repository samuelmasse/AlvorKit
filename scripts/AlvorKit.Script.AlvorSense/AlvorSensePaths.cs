namespace AlvorKit;

/// <summary>Centralizes file and directory names used by persistent AlvorSense sessions.</summary>
internal static class AlvorSensePaths
{
    /// <summary>Gets the default root directory for persistent AlvorSense sessions.</summary>
    internal static string Root => Path.Combine("out", "alvorsense-sessions");

    /// <summary>Gets a session directory for the given id.</summary>
    internal static string SessionDir(string id) => Path.Combine(Root, id);

    /// <summary>Gets the session manifest path.</summary>
    internal static string Manifest(string sessionDir) => Path.Combine(sessionDir, "session.json");

    /// <summary>Gets the host ready marker path.</summary>
    internal static string Ready(string sessionDir) => Path.Combine(sessionDir, "ready.json");

    /// <summary>Gets the isolated runtime directory used by the detached host process.</summary>
    internal static string HostRuntime(string sessionDir) => Path.Combine(sessionDir, "host-runtime");

    /// <summary>Gets the immutable output copy used by an editable target launch.</summary>
    internal static string EditableArtifacts(string sessionDir) => Path.Combine(sessionDir, "editable-artifacts");

    /// <summary>Gets the immutable Source Update launch manifest.</summary>
    internal static string EditableLaunchManifest(string sessionDir) => Path.Combine(sessionDir, "editable-launch.json");

    /// <summary>Gets a request path before it is atomically committed.</summary>
    internal static string RequestTemp(string sessionDir, string id) => Path.Combine(sessionDir, "requests", id + ".tmp");

    /// <summary>Gets a committed request path.</summary>
    internal static string Request(string sessionDir, string id) => Path.Combine(sessionDir, "requests", id + ".json");

    /// <summary>Gets a response path.</summary>
    internal static string Response(string sessionDir, string id) => Path.Combine(sessionDir, "responses", id + ".json");

    /// <summary>Gets the target stdout log path.</summary>
    internal static string Stdout(string sessionDir) => Path.Combine(sessionDir, "stdout.log");

    /// <summary>Gets the target stderr log path.</summary>
    internal static string Stderr(string sessionDir) => Path.Combine(sessionDir, "stderr.log");

    /// <summary>Gets the live-events JSONL log path for a session.</summary>
    internal static string LiveEvents(string sessionDir) => Path.Combine(sessionDir, "live-events.jsonl");

    /// <summary>Gets the machine-wide directory storing active session discovery manifests.</summary>
    internal static string DiscoveryRoot()
    {
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var baseDir = string.IsNullOrWhiteSpace(localAppData) ? Path.GetTempPath() : localAppData;
        return Path.Combine(baseDir, "AlvorKit", "AlvorSense");
    }

    /// <summary>Gets the default global discovery manifest path for a session id.</summary>
    internal static string DiscoveryManifest(string sessionId) =>
        DiscoveryManifest(DiscoveryRoot(), sessionId);

    /// <summary>Gets the discovery manifest path for a session id under an explicit root directory.</summary>
    internal static string DiscoveryManifest(string discoveryRoot, string sessionId) =>
        Path.Combine(discoveryRoot, sessionId + ".json");
}
