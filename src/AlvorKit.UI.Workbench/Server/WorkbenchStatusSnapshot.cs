namespace AlvorKit;

/// <summary>Live backend status snapshot combined with server metadata to serve <c>GET /api/status</c>.</summary>
/// <param name="Story">Active mounted story identifier, or empty string if none.</param>
/// <param name="Viewport">Active formatted viewport spec such as <c>1280x720@1.0</c>.</param>
/// <param name="ErrorCount">Audit error count for the active story.</param>
/// <param name="WarningCount">Audit warning count for the active story.</param>
/// <param name="Generation">Current hot-reload generation number.</param>
/// <param name="WindowVisible">Whether the interactive <c>--watch</c> window is currently visible.</param>
/// <param name="Audit">Latest structured <see cref="BridgeUiAuditReport"/>, if available.</param>
public record WorkbenchStatusSnapshot(
    string Story,
    string Viewport,
    int ErrorCount,
    int WarningCount,
    int Generation,
    bool WindowVisible,
    BridgeUiAuditReport? Audit);
