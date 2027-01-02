namespace AlvorKit;

/// <summary>Thread-safe bounded ring buffer of live SSE telemetry events (<c>frame</c>, <c>audit</c>, <c>interaction</c>).</summary>
/// <param name="capacity">Maximum number of recent live events retained in memory.</param>
internal class BridgeLiveEventBuffer(int capacity)
{
    /// <summary>Default number of recent live events retained in memory.</summary>
    internal const int DefaultCapacity = 256;

    private readonly Lock gate = new();
    private readonly BridgeLiveEvent[] ring = new BridgeLiveEvent[ValidateCapacity(capacity)];
    private long latestSequence;
    private int count;
    private TaskCompletionSource signal = CreateSignal();

    /// <summary>Gets the latest recorded live event sequence number.</summary>
    internal long LatestSequence
    {
        get
        {
            lock (gate)
                return latestSequence;
        }
    }

    /// <summary>Creates a live event buffer with <see cref="DefaultCapacity"/>.</summary>
    internal BridgeLiveEventBuffer() : this(DefaultCapacity) { }

    /// <summary>Appends one named telemetry event with a compact JSON payload and wakes waiting SSE clients.</summary>
    internal void Record(string eventName, object payload)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(eventName);
        ArgumentNullException.ThrowIfNull(payload);

        var json = JsonSerializer.Serialize(payload, BridgeJson.Compact);
        var nowUtc = DateTimeOffset.UtcNow;
        TaskCompletionSource previousSignal;

        lock (gate)
        {
            var seq = ++latestSequence;
            ring[(seq - 1) % ring.Length] = new(seq, nowUtc, eventName, json);

            if (count < ring.Length)
                count++;

            previousSignal = signal;
            signal = CreateSignal();
        }

        previousSignal.TrySetResult();
    }

    /// <summary>Returns retained live events strictly newer than <paramref name="sinceSequence"/> in publication order.</summary>
    internal (long LatestSequence, BridgeLiveEvent[] Events) SnapshotSince(long sinceSequence)
    {
        lock (gate)
        {
            if (count == 0)
                return (0, []);

            var oldest = latestSequence - count + 1;
            var start = Math.Max(oldest, sinceSequence + 1);

            if (start > latestSequence)
                return (latestSequence, []);

            var length = (int)(latestSequence - start + 1);
            var events = new BridgeLiveEvent[length];

            for (var i = 0; i < length; i++)
                events[i] = ring[(start + i - 1) % ring.Length];

            return (latestSequence, events);
        }
    }

    /// <summary>Returns a task that completes as soon as an event newer than <paramref name="seenSequence"/> is published.</summary>
    internal Task GetChangeTask(long seenSequence)
    {
        lock (gate)
            return latestSequence > seenSequence ? Task.CompletedTask : signal.Task;
    }

    private static int ValidateCapacity(int capacity) =>
        capacity > 0
            ? capacity
            : throw new ArgumentOutOfRangeException(nameof(capacity), "Live event capacity must be positive.");

    private static TaskCompletionSource CreateSignal() =>
        new(TaskCreationOptions.RunContinuationsAsynchronously);
}
