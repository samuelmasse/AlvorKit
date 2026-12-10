namespace AlvorKit;

/// <summary>Thread-safe bounded ring buffer of scope and service events with async wakeup for SSE listeners.</summary>
/// <param name="capacity">Maximum number of recent events retained in memory.</param>
internal class BridgeScopeLog(int capacity)
{
    /// <summary>Default number of recent events retained in memory.</summary>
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

            previousSignal = AppendLocked(
                nowUtc,
                change.Revision,
                "Scope",
                change.Kind.ToString(),
                node.Id.Value,
                node.ParentId?.Value,
                node.ScopeType,
                node.Label,
                null,
                durationMs);
        }

        previousSignal.TrySetResult();
    }

    /// <summary>Appends one service resolution event to the ring buffer and wakes waiting SSE streams.</summary>
    internal void RecordService(InjectorScopeInstanceAdded added, long revision)
    {
        var nowUtc = DateTimeOffset.UtcNow;
        TaskCompletionSource previousSignal;

        lock (gate)
        {
            previousSignal = AppendLocked(
                nowUtc,
                revision,
                "Service",
                "Resolved",
                added.ScopeId.Value,
                null,
                added.ScopeType,
                added.ScopeLabel,
                added.ImplementationType,
                null);
        }

        previousSignal.TrySetResult();
    }

    /// <summary>Appends one operational Bridge event (such as Eval or Patch) and wakes waiting SSE streams.</summary>
    internal void RecordDiagnostic(
        string category,
        string kind,
        long scopeId,
        string label,
        double? durationMs,
        long revision)
    {
        var nowUtc = DateTimeOffset.UtcNow;
        TaskCompletionSource previousSignal;

        lock (gate)
        {
            previousSignal = AppendLocked(
                nowUtc, revision, category, kind, scopeId, null, category, label, null, durationMs);
        }

        previousSignal.TrySetResult();
    }

    /// <summary>Returns retained events strictly newer than <paramref name="sinceSequence"/>, optionally including services.</summary>
    internal BridgeScopeEventPage SnapshotSince(long sinceSequence, bool includeServices)
    {
        lock (gate)
        {
            if (count == 0)
                return new(0, 0, ring.Length, []);

            var oldest = latestSequence - count + 1;
            var start = Math.Max(oldest, sinceSequence + 1);

            if (start > latestSequence)
                return new(latestSequence, oldest, ring.Length, []);

            var events = new List<BridgeScopeEvent>((int)(latestSequence - start + 1));

            for (var seq = start; seq <= latestSequence; seq++)
            {
                var entry = ring[(seq - 1) % ring.Length];

                if (includeServices || entry.Category != "Service")
                    events.Add(entry);
            }

            return new(latestSequence, oldest, ring.Length, [.. events]);
        }
    }

    /// <summary>Returns a task that completes as soon as an event newer than <paramref name="seenSequence"/> exists.</summary>
    internal Task GetChangeTask(long seenSequence)
    {
        lock (gate)
            return latestSequence > seenSequence ? Task.CompletedTask : signal.Task;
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

    private TaskCompletionSource AppendLocked(
        DateTimeOffset timestampUtc,
        long revision,
        string category,
        string kind,
        long scopeId,
        long? parentId,
        string scopeType,
        string? label,
        string? serviceType,
        double? durationMs)
    {
        var sequence = ++latestSequence;
        var entry = new BridgeScopeEvent(
            sequence,
            timestampUtc,
            revision,
            category,
            kind,
            scopeId,
            parentId,
            scopeType,
            label,
            serviceType,
            durationMs);

        ring[(sequence - 1) % ring.Length] = entry;

        if (count < ring.Length)
            count++;

        var previousSignal = signal;
        signal = CreateSignal();
        return previousSignal;
    }

    private static int ValidateCapacity(int capacity) =>
        capacity > 0
            ? capacity
            : throw new ArgumentOutOfRangeException(nameof(capacity), "Scope log capacity must be positive.");

    private static TaskCompletionSource CreateSignal() =>
        new(TaskCreationOptions.RunContinuationsAsynchronously);
}
