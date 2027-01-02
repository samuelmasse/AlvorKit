namespace AlvorKit;

/// <summary>One layout, typography, glyph, overlap, or focusability defect detected in a live UI tree.</summary>
/// <param name="Code">Stable machine-readable diagnostic code (see <see cref="BridgeUiAuditCode"/>).</param>
/// <param name="Severity">Wire severity string (<c>error</c> or <c>warning</c>).</param>
/// <param name="Path">Slash-delimited node path from the owning surface root to the audited node.</param>
/// <param name="UiKey">Optional semantic UI key assigned to the audited node, when present.</param>
/// <param name="EntId">Live UI Ent identifier.</param>
/// <param name="Measured">Measured content or overlap dimensions, when applicable.</param>
/// <param name="Available">Available container or viewport dimensions, when applicable.</param>
/// <param name="Rect">Resolved logical bounds <c>[x, y, width, height]</c>.</param>
/// <param name="ScreenRect">Resolved physical canvas bounds <c>[x, y, width, height]</c>.</param>
public record BridgeUiAuditDiagnostic(
    string Code,
    string Severity,
    string Path,
    string? UiKey,
    long EntId,
    BridgeUiAuditSize? Measured,
    BridgeUiAuditSize? Available,
    float[] Rect,
    float[] ScreenRect);
