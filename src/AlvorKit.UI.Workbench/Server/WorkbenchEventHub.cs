namespace AlvorKit;

/// <summary>Thread-safe ring buffer and async fan-out hub for named Server-Sent Events pushed by <see cref="WorkbenchServer"/>.</summary>
public class WorkbenchEventHub
{
    private const int MaxBufferedEvents = 256;

    private readonly Lock gate = new();
    private readonly Queue<WorkbenchSseEntry> entries = new();
    private TaskCompletionSource<bool> waiter = CreateWaiter();
    private long sequence;

    /// <summary>Gets the latest published monotonic event sequence number.</summary>
    public long LatestSequence
    {
        get
        {
            lock (gate)
                return sequence;
        }
    }

    /// <summary>Serializes <paramref name="payload"/> as camelCase JSON and publishes it under <paramref name="eventName"/>.</summary>
    public void Publish<T>(string eventName, T payload)
    {
        var json = JsonSerializer.Serialize(payload, WorkbenchJson.Compact);
        PublishRaw(eventName, json);
    }

    /// <summary>Publishes a pre-serialized JSON payload under <paramref name="eventName"/> and wakes all SSE listeners.</summary>
    public void PublishRaw(string eventName, string jsonPayload)
    {
        TaskCompletionSource<bool> toWake;

        lock (gate)
        {
            sequence++;
            entries.Enqueue(new(sequence, eventName, jsonPayload));

            while (entries.Count > MaxBufferedEvents)
                entries.Dequeue();

            toWake = waiter;
            waiter = CreateWaiter();
        }

        toWake.TrySetResult(true);
    }

    /// <summary>Returns all buffered events published strictly after <paramref name="lastSeenSequence"/>.</summary>
    internal (long LatestSequence, WorkbenchSseEntry[] Batch) SnapshotSince(long lastSeenSequence)
    {
        lock (gate)
        {
            if (sequence <= lastSeenSequence || entries.Count == 0)
                return (sequence, []);

            List<WorkbenchSseEntry> batch = [];

            foreach (var entry in entries)
            {
                if (entry.Sequence > lastSeenSequence)
                    batch.Add(entry);
            }

            return (sequence, [.. batch]);
        }
    }

    /// <summary>Returns a task completing as soon as a new event arrives after <paramref name="lastSeenSequence"/>.</summary>
    internal Task WaitNextAsync(long lastSeenSequence)
    {
        lock (gate)
            return sequence > lastSeenSequence ? Task.CompletedTask : waiter.Task;
    }

    private static TaskCompletionSource<bool> CreateWaiter() =>
        new(TaskCreationOptions.RunContinuationsAsynchronously);
}
