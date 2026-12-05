namespace AlvorKit;

/// <summary>Token-free public summary returned by the session endpoint and browser UI.</summary>
/// <param name="ProtocolVersion">Bridge wire and HTTP schema version.</param>
/// <param name="SessionId">Unique identifier for this process session.</param>
/// <param name="Name">Human-readable application name.</param>
/// <param name="ProcessId">Operating system process identifier of the host.</param>
/// <param name="Port">Bound loopback TCP port.</param>
/// <param name="Url">Base loopback HTTP URL for this session.</param>
/// <param name="StartedUtc">UTC timestamp when the host started listening.</param>
public record BridgeSessionSummary(
    int ProtocolVersion,
    string SessionId,
    string Name,
    int ProcessId,
    int Port,
    string Url,
    DateTimeOffset StartedUtc)
{
    /// <summary>Creates a token-free summary from a running session manifest.</summary>
    internal static BridgeSessionSummary From(BridgeSessionManifest manifest) =>
        new(
            manifest.ProtocolVersion,
            manifest.SessionId,
            manifest.Name,
            manifest.ProcessId,
            manifest.Port,
            manifest.Url,
            manifest.StartedUtc);
}
