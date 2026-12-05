namespace AlvorKit;

/// <summary>Finds running loopback AlvorBridge sessions through per-user discovery manifests.</summary>
/// <param name="directory">Directory searched for AlvorBridge session manifests.</param>
public class BridgeDiscovery(string directory)
{
    /// <summary>Gets the default per-user directory used for AlvorBridge session manifests.</summary>
    public static string DefaultDirectory =>
        Path.Join(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AlvorKit", "AlvorBridge");

    /// <summary>Gets the directory searched by this discovery instance.</summary>
    public string Directory => directory;

    /// <summary>Creates a discovery reader targeting the default per-user directory.</summary>
    public BridgeDiscovery() : this(DefaultDirectory) { }

    /// <summary>Lists all valid session manifests whose owning process is still running, newest first.</summary>
    public BridgeSessionManifest[] List()
    {
        if (!System.IO.Directory.Exists(directory))
            return [];

        var sessions = new List<BridgeSessionManifest>();

        foreach (var path in System.IO.Directory.GetFiles(directory, "*.json"))
        {
            var session = Read(path);

            if (session != null && IsAlive(session.ProcessId))
                sessions.Add(session);
        }

        return [.. sessions.OrderByDescending(static x => x.StartedUtc)];
    }

    /// <summary>Finds the newest running session matching an exact session id or application name.</summary>
    public BridgeSessionManifest Find(string selector)
    {
        foreach (var session in List())
        {
            if (session.SessionId == selector || session.Name == selector)
                return session;
        }

        throw new InvalidOperationException($"No running AlvorBridge session matches '{selector}'.");
    }

    private static BridgeSessionManifest? Read(string path)
    {
        try
        {
            return JsonSerializer.Deserialize<BridgeSessionManifest>(File.ReadAllText(path), BridgeJson.Manifest);
        }
        catch (Exception exception) when (
            exception is IOException
            or JsonException
            or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static bool IsAlive(int processId)
    {
        try
        {
            using var process = Process.GetProcessById(processId);
            return !process.HasExited;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }
}
