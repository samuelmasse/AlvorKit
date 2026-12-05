namespace AlvorKit;

/// <summary>One recorded scope lifecycle or label event exposed by AlvorBridge.</summary>
/// <param name="Sequence">Monotonic per-session event sequence number starting at one.</param>
/// <param name="TimestampUtc">UTC timestamp when the transition occurred.</param>
/// <param name="Revision">Scope graph revision assigned to this transition.</param>
/// <param name="Kind">Transition kind name (Created, Labeled, Ending, or Ended).</param>
/// <param name="ScopeId">Identifier of the scope that changed.</param>
/// <param name="ParentId">Parent scope identifier, or null for the root scope.</param>
/// <param name="ScopeType">Full CLR name of the scope type.</param>
/// <param name="Label">Scope diagnostic label at the time of the transition, if any.</param>
/// <param name="DurationMs">Observed lifetime in milliseconds on Ended events when creation time was known.</param>
public record BridgeScopeEvent(
    long Sequence,
    DateTimeOffset TimestampUtc,
    long Revision,
    string Kind,
    long ScopeId,
    long? ParentId,
    string ScopeType,
    string? Label,
    double? DurationMs);
