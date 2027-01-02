namespace AlvorKit;

/// <summary>Request payload for <c>POST /api/interact</c>.</summary>
/// <param name="Action">Interaction action: <c>click-text</c>, <c>hover-text</c>, <c>click-id</c>, or <c>press-key</c>.</param>
/// <param name="Text">Visible text query for <c>click-text</c> or <c>hover-text</c>.</param>
/// <param name="Key">Semantic UI key for <c>click-id</c>, or key enum name for <c>press-key</c>.</param>
/// <param name="Exact">Whether text matching requires an exact trimmed case-insensitive match.</param>
/// <param name="Index">Zero-based index among matching visible controls.</param>
public record WorkbenchInteractRequest(
    string Action,
    string? Text,
    string? Key,
    bool Exact,
    int Index);
