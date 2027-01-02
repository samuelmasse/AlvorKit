namespace AlvorKit;

/// <summary>Request payload for <c>POST /api/scopes/{id}/ui/interact</c>.</summary>
/// <param name="Action">Semantic action name: <c>click-text</c>, <c>hover-text</c>, or <c>click-id</c>.</param>
/// <param name="Text">Visible text query used by <c>click-text</c> and <c>hover-text</c>.</param>
/// <param name="Key">Exact semantic UI key used by <c>click-id</c>.</param>
/// <param name="Exact">Whether text matching requires an exact trimmed string match rather than a substring match.</param>
/// <param name="Index">Zero-based match index when multiple visible controls match <paramref name="Text"/>.</param>
public record BridgeUiInteractRequest(
    string Action,
    string? Text,
    string? Key,
    bool Exact,
    int Index);
