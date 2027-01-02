namespace AlvorKit;

/// <summary>Provides UI-agnostic element lookup, hierarchy formatting, and layout auditing for agent commands.</summary>
public interface IAgentUiLocator
{
    /// <summary>Locates a UI element by visible label text.</summary>
    /// <param name="query">Text query to match against UI labels.</param>
    /// <param name="exact">When <see langword="true" />, requires an exact match instead of a substring match.</param>
    /// <param name="index">Zero-based match index when multiple elements match.</param>
    /// <param name="target">Receives the located UI target when found.</param>
    /// <returns><see langword="true" /> when a matching UI element was located.</returns>
    bool TryLocateByText(string query, bool exact, int index, out AgentUiTarget target);

    /// <summary>Locates a UI element by its stable UI key.</summary>
    /// <param name="key">Stable UI key identifying the element.</param>
    /// <param name="target">Receives the located UI target when found.</param>
    /// <returns><see langword="true" /> when a matching UI element was located.</returns>
    bool TryLocateByKey(string key, out AgentUiTarget target);

    /// <summary>Formats an indented textual view of the current UI tree.</summary>
    /// <param name="visibleOnly">When <see langword="true" />, omits hidden or non-visible UI nodes.</param>
    /// <returns>The formatted UI tree text.</returns>
    string FormatTree(bool visibleOnly);

    /// <summary>Runs a UI layout audit over the current hierarchy.</summary>
    /// <returns>A summary containing counts, compact report text, and JSON output.</returns>
    AgentUiAuditSummary RunAudit();
}
