namespace AlvorKit;

/// <summary>Per-user discovery manifest written for a running AlvorBridge session.</summary>
/// <param name="ProtocolVersion">Bridge wire and HTTP schema version.</param>
/// <param name="SessionId">Unique identifier for this process session.</param>
/// <param name="Name">Human-readable application name.</param>
/// <param name="ProcessId">Operating system process identifier of the host.</param>
/// <param name="Port">Bound loopback TCP port.</param>
/// <param name="Url">Base loopback HTTP URL for the browser UI and JSON API.</param>
/// <param name="Token">Random per-session capability token stored only in memory and this manifest.</param>
/// <param name="StartedUtc">UTC timestamp when the host started listening.</param>
/// <param name="ManifestPath">Full path of this discovery manifest file.</param>
/// <param name="AlvorSenseSessionId">Optional paired AlvorSense session identifier for visual automation pairing.</param>
[method: JsonConstructor]
public record BridgeSessionManifest(
    int ProtocolVersion,
    string SessionId,
    string Name,
    int ProcessId,
    int Port,
    string Url,
    string Token,
    DateTimeOffset StartedUtc,
    string ManifestPath,
    string? AlvorSenseSessionId)
{
    /// <summary>Creates a session manifest without a paired AlvorSense session identifier.</summary>
    public BridgeSessionManifest(
        int protocolVersion,
        string sessionId,
        string name,
        int processId,
        int port,
        string url,
        string token,
        DateTimeOffset startedUtc,
        string manifestPath)
        : this(protocolVersion, sessionId, name, processId, port, url, token, startedUtc, manifestPath, null) { }
}
