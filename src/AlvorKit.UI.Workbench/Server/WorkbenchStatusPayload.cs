namespace AlvorKit;

/// <summary>JSON payload served by <c>GET /api/status</c> for CLI clients and <c>alvd</c>.</summary>
/// <param name="SessionId">Unique running workbench session identifier.</param>
/// <param name="Name">Human-readable workbench application name.</param>
/// <param name="RepoRoot">Absolute repository root directory.</param>
/// <param name="Story">Active mounted story identifier.</param>
/// <param name="ActiveStory">Alias of <paramref name="Story"/> matching <c>alvd</c> metadata probes.</param>
/// <param name="Viewport">Active formatted viewport specification.</param>
/// <param name="ErrorCount">Latest audit error count.</param>
/// <param name="WarningCount">Latest audit warning count.</param>
/// <param name="Generation">Current reload generation number.</param>
/// <param name="WindowVisible">Whether the interactive watch window is visible.</param>
/// <param name="UptimeSeconds">Elapsed daemon uptime in seconds.</param>
/// <param name="BaseFingerprint">Tier C base-assembly <see cref="SHA256"/> fingerprint.</param>
/// <param name="Audit">Latest audit report, when available.</param>
public record WorkbenchStatusPayload(
    string SessionId,
    string Name,
    string RepoRoot,
    string Story,
    string ActiveStory,
    string Viewport,
    int ErrorCount,
    int WarningCount,
    int Generation,
    bool WindowVisible,
    double UptimeSeconds,
    string BaseFingerprint,
    BridgeUiAuditReport? Audit);
