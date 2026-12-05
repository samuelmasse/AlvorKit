namespace AlvorKit;

/// <summary>One recorded scope lifecycle or service resolution event exposed by AlvorBridge.</summary>
/// <param name="Sequence">Monotonic per-session event sequence number starting at one.</param>
/// <param name="TimestampUtc">UTC timestamp when the event occurred.</param>
/// <param name="Revision">Scope graph revision at the time of this event.</param>
/// <param name="Category">Event category (Scope or Service).</param>
/// <param name="Kind">Transition kind name (Created, Labeled, Ending, Ended, or Resolved).</param>
/// <param name="ScopeId">Identifier of the owning or affected scope.</param>
/// <param name="ParentId">Parent scope identifier on scope transitions, or null.</param>
/// <param name="ScopeType">Full CLR name of the scope type.</param>
/// <param name="Label">Scope diagnostic label at the time of the event, if any.</param>
/// <param name="ServiceType">Full CLR name of the resolved service type on Service events, or null.</param>
/// <param name="DurationMs">Observed lifetime in milliseconds on Ended events when creation time was known.</param>
public record BridgeScopeEvent(
    long Sequence,
    DateTimeOffset TimestampUtc,
    long Revision,
    string Category,
    string Kind,
    long ScopeId,
    long? ParentId,
    string ScopeType,
    string? Label,
    string? ServiceType,
    double? DurationMs);
