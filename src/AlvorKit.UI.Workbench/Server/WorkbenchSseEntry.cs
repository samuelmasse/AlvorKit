namespace AlvorKit;

/// <summary>One buffered Server-Sent Event frame stored in <see cref="WorkbenchEventHub"/>.</summary>
/// <param name="Sequence">Monotonic event sequence number.</param>
/// <param name="EventName">SSE event name such as <c>frame</c>, <c>reload</c>, <c>verify</c>, <c>audit</c>, or <c>interaction</c>.</param>
/// <param name="JsonPayload">Compact camelCase JSON payload line.</param>
internal readonly record struct WorkbenchSseEntry(long Sequence, string EventName, string JsonPayload);
