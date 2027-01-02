namespace AlvorKit;

/// <summary>Live SSE <c>interaction</c> event payload published when a semantic UI action is executed.</summary>
/// <param name="Action">Executed action name (<c>click-text</c>, <c>hover-text</c>, or <c>click-id</c>).</param>
/// <param name="Target">Requested text query or semantic UI key.</param>
/// <param name="NodePath">Slash-delimited hierarchy path of the matched UI node.</param>
/// <param name="UiKey">Optional semantic UI key assigned to the matched node.</param>
/// <param name="X">Physical canvas X coordinate in pixels.</param>
/// <param name="Y">Physical canvas Y coordinate in pixels.</param>
/// <param name="TimestampUtc">UTC timestamp when the interaction was executed.</param>
public record BridgeInteractionEvent(
    string Action,
    string? Target,
    string? NodePath,
    string? UiKey,
    float X,
    float Y,
    DateTimeOffset TimestampUtc);
