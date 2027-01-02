namespace AlvorKit;

/// <summary>Optional dev-only UI layout, typography, glyph, and focusability auditor for AlvorBridge.</summary>
public interface IBridgeUiAuditor
{
    /// <summary>Attempts to audit all live UI surfaces owned directly by <paramref name="scope"/>.</summary>
    bool TryAuditUi(InjectorScope scope, out BridgeUiAuditReport report);
}
