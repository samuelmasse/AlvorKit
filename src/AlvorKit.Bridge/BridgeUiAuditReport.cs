namespace AlvorKit;

/// <summary>Structured layout, typography, glyph, and focusability audit report returned by <c>/ui/audit</c>.</summary>
/// <param name="Viewport">Formatted viewport and scale summary such as <c>1280x720@1.0</c>.</param>
/// <param name="Story">Optional story or workbench view identifier associated with the audited UI tree.</param>
/// <param name="ErrorCount">Count of diagnostics with <c>error</c> severity.</param>
/// <param name="WarningCount">Count of diagnostics with <c>warning</c> severity.</param>
/// <param name="NodeCount">Total active UI nodes inspected across audited surfaces.</param>
/// <param name="Diagnostics">Ordered diagnostics emitted during the audit pass.</param>
public record BridgeUiAuditReport(
    string Viewport,
    string Story,
    int ErrorCount,
    int WarningCount,
    int NodeCount,
    BridgeUiAuditDiagnostic[] Diagnostics);
