namespace AlvorKit;

/// <summary>One pre-serialized live telemetry event queued for AlvorBridge SSE subscribers.</summary>
/// <param name="Sequence">Monotonic process-wide sequence number for this live event.</param>
/// <param name="TimestampUtc">UTC timestamp when the event was published.</param>
/// <param name="EventName">SSE event name such as <c>frame</c>, <c>audit</c>, or <c>interaction</c>.</param>
/// <param name="JsonPayload">Compact UTF-8 JSON payload written in the SSE <c>data:</c> line.</param>
internal readonly record struct BridgeLiveEvent(
    long Sequence,
    DateTimeOffset TimestampUtc,
    string EventName,
    string JsonPayload);
