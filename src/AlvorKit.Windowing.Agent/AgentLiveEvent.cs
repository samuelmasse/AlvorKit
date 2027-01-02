namespace AlvorKit;

/// <summary>Represents one structured live interaction or diagnostic event emitted by an agent window host.</summary>
/// <param name="Kind">Short event category such as <c>click-text</c>, <c>hover-text</c>, <c>move</c>, or <c>screenshot</c>.</param>
/// <param name="Label">Human-readable summary label for the event or resolved target.</param>
/// <param name="Query">Optional lookup query supplied by the caller.</param>
/// <param name="UiKey">Optional stable UI key for a resolved target.</param>
/// <param name="X">Optional client-space X coordinate associated with the event.</param>
/// <param name="Y">Optional client-space Y coordinate associated with the event.</param>
/// <param name="Path">Optional file path such as a saved screenshot path.</param>
/// <param name="TimestampUtc">UTC timestamp when the event was recorded.</param>
public readonly record struct AgentLiveEvent(
    string Kind,
    string Label,
    string? Query,
    string? UiKey,
    float? X,
    float? Y,
    string? Path,
    DateTimeOffset TimestampUtc);
