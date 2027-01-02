namespace AlvorKit;

/// <summary>Token-free public summary returned by the session endpoint and browser UI.</summary>
/// <param name="ProtocolVersion">Bridge wire and HTTP schema version.</param>
/// <param name="SessionId">Unique identifier for this process session.</param>
/// <param name="Name">Human-readable application name.</param>
/// <param name="ProcessId">Operating system process identifier of the host.</param>
/// <param name="Port">Bound loopback TCP port.</param>
/// <param name="Url">Base loopback HTTP URL for this session.</param>
/// <param name="StartedUtc">UTC timestamp when the host started listening.</param>
/// <param name="HasClock">Whether a simulation clock controller is registered on this host.</param>
/// <param name="HasActions">Whether any discoverable dev actions are registered on this host.</param>
/// <param name="HasPatch">Whether Debug EnC hot patching is enabled on this host.</param>
/// <param name="HasUi">Whether a UI debug view provider is registered on this host.</param>
/// <param name="AlvorSenseSessionId">Optional paired AlvorSense session identifier.</param>
public record BridgeSessionSummary(
    int ProtocolVersion,
    string SessionId,
    string Name,
    int ProcessId,
    int Port,
    string Url,
    DateTimeOffset StartedUtc,
    bool HasClock,
    bool HasActions,
    bool HasPatch,
    bool HasUi,
    string? AlvorSenseSessionId)
{
    /// <summary>Creates a token-free summary from a running session manifest, extensions, and live code state.</summary>
    internal static BridgeSessionSummary From(
        BridgeSessionManifest manifest,
        BridgeExtensions extensions,
        BridgeTelemetry telemetry) =>
        new(
            manifest.ProtocolVersion,
            manifest.SessionId,
            manifest.Name,
            manifest.ProcessId,
            manifest.Port,
            manifest.Url,
            manifest.StartedUtc,
            extensions.Runtime.HasClock,
            extensions.Runtime.HasActions,
            telemetry.Code.HasPatch,
            extensions.HasUiViews,
            manifest.AlvorSenseSessionId);
}
