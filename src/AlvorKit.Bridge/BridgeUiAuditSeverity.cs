namespace AlvorKit;

/// <summary>Canonical wire severity strings emitted by <see cref="BridgeUiAuditDiagnostic"/>.</summary>
public static class BridgeUiAuditSeverity
{
    /// <summary>Severity indicating a layout overflow, text clipping, missing glyph, or overlap defect.</summary>
    public const string Error = "error";

    /// <summary>Severity indicating a likely layout hazard or unreachable focusable control.</summary>
    public const string Warning = "warning";
}
