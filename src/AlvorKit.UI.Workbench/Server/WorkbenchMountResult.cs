namespace AlvorKit;

/// <summary>Result payload returned by <c>POST /api/mount</c>.</summary>
/// <param name="Ok">Whether mounting succeeded.</param>
/// <param name="Story">Mounted story identifier.</param>
/// <param name="Viewport">Active viewport specification.</param>
/// <param name="ErrorCount">Audit error count after mount and play.</param>
/// <param name="WarningCount">Audit warning count after mount and play.</param>
/// <param name="Audit">Full audit report, when available.</param>
/// <param name="Error">Error message when <paramref name="Ok"/> is <see langword="false"/>.</param>
public record WorkbenchMountResult(
    bool Ok,
    string Story,
    string Viewport,
    int ErrorCount,
    int WarningCount,
    BridgeUiAuditReport? Audit,
    string? Error);
