namespace AlvorKit;

/// <summary>Thread-safe bounded ring buffer of scope transitions with instant async wakeup for SSE listeners.</summary>
/// <param name="capacity">Maximum number of recent scope events retained in memory.</param>
internal class BridgeScopeLog(int capacity)
{
    /// <summary>Default number of recent scope events retained in memory.</summary>
    internal const int DefaultCapacity = 512;

    private readonly Lock gate = new();
    private readonly BridgeScopeEvent[] ring = new BridgeScopeEvent[ValidateCapacity(capacity)];
    private readonly Dictionary<long, long> createdTimestamps = [];
    private long latestSequence;
    private int count;
    private TaskCompletionSource signal = CreateSignal();

    /// <summary>Creates a scope log using <see cref="DefaultCapacity"/>.</summary>
    internal BridgeScopeLog() : this(DefaultCapacity) { }

    /// <summary>Seeds creation timestamps for scopes that were already active before the bridge started.</summary>
    internal void SeedActive(InjectorScopeGraphSnapshot snapshot)
    {
        var now = Stopwatch.GetTimestamp();

        lock (gate)
        {
            foreach (var node in snapshot.Nodes)
            {
                if (node.Lifecycle == InjectorScopeLifecycle.Active)
                    createdTimestamps.TryAdd(node.Id.Value, now);
            }
        }
    }

    /// <summary>Appends one scope graph transition to the ring buffer and wakes waiting SSE streams.</summary>
    internal void Record(InjectorScopeChange change)
    {
        var nowTicks = Stopwatch.GetTimestamp();
        var nowUtc = DateTimeOffset.UtcNow;
        var node = change.Node;
        TaskCompletionSource previousSignal;

        lock (gate)
        {
            double? durationMs = null;

            if (change.Kind == InjectorScopeChangeKind.Created)
            {
                createdTimestamps[node.Id.Value] = nowTicks;
            }
            else if (change.Kind == InjectorScopeChangeKind.Ended
                && createdTimestamps.Remove(node.Id.Value, out var startedTicks))
            {
                durationMs = Math.Round(Stopwatch.GetElapsedTime(startedTicks, nowTicks).TotalMilliseconds, 2);
            }

            var sequence = ++latestSequence;
            var entry = new BridgeScopeEvent(
                sequence,
                nowUtc,
                change.Revision,
                change.Kind.ToString(),
                node.Id.Value,
                node.ParentId?.Value,
                node.ScopeType,
                node.Label,
                durationMs);

            ring[(sequence - 1) % ring.Length] = entry;

            if (count < ring.Length)
                count++;

            previousSignal = signal;
            signal = CreateSignal();
        }

        previousSignal.TrySetResult();
    }

    /// <summary>Returns all retained events whose sequence number is strictly greater than <paramref name="sinceSequence"/>.</summary>
    internal BridgeScopeEventPage SnapshotSince(long sinceSequence)
    {
        lock (gate)
        {
            if (count == 0)
                return new(0, 0, ring.Length, []);

            var oldest = latestSequence - count + 1;
            var start = Math.Max(oldest, sinceSequence + 1);

            if (start > latestSequence)
                return new(latestSequence, oldest, ring.Length, []);

            var length = (int)(latestSequence - start + 1);
            var events = new BridgeScopeEvent[length];

            for (var i = 0; i < length; i++)
                events[i] = ring[(start + i - 1) % ring.Length];

            return new(latestSequence, oldest, ring.Length, events);
        }
    }

    /// <summary>Waits until a newer event arrives or <paramref name="timeoutMs"/> elapses.</summary>
    internal async Task<bool> WaitForChangeAsync(long seenSequence, int timeoutMs, CancellationToken cancellationToken)
    {
        Task waitTask;

        lock (gate)
        {
            if (latestSequence > seenSequence)
                return true;

            waitTask = signal.Task;
        }

        try
        {
            await waitTask.WaitAsync(TimeSpan.FromMilliseconds(timeoutMs), cancellationToken);
            return true;
        }
        catch (TimeoutException)
        {
            return false;
        }
    }

    private static int ValidateCapacity(int capacity) =>
        capacity > 0
            ? capacity
            : throw new ArgumentOutOfRangeException(nameof(capacity), "Scope log capacity must be positive.");

    private static TaskCompletionSource CreateSignal() =>
        new(TaskCreationOptions.RunContinuationsAsynchronously);
}
