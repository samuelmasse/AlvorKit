namespace AlvorKit;

/// <summary>Snapshot of the game-thread heartbeat and frozen-inspection lane returned by <c>GET /api/heartbeat</c>.</summary>
/// <param name="Enabled">Whether the heartbeat lane has started.</param>
/// <param name="IsFrozen">Whether at least one frame has completed and the last beat is older than <paramref name="ThresholdMs"/>.</param>
/// <param name="FrameCount">Total frame heartbeats recorded since startup.</param>
/// <param name="HeartbeatAgeMs">Elapsed milliseconds since the last recorded frame heartbeat.</param>
/// <param name="ThresholdMs">Elapsed threshold in milliseconds before the frame loop is treated as frozen.</param>
/// <param name="InspectorAlive">Whether the dormant frozen-inspection thread is alive.</param>
/// <param name="InspectionRunning">Whether a frozen eval command is currently executing on the inspection thread.</param>
public record BridgeHeartbeatSnapshot(
    bool Enabled,
    bool IsFrozen,
    long FrameCount,
    double HeartbeatAgeMs,
    double ThresholdMs,
    bool InspectorAlive,
    bool InspectionRunning);

/// <summary>Tracks allocation-free frame heartbeats and runs frozen eval commands only when the main frame loop stalls.</summary>
internal class BridgeHeartbeatLane : IDisposable
{
    private const double DefaultThresholdMs = 1_000;

    private readonly ConcurrentQueue<PendingFrozenWork> pending = new();
    private readonly AutoResetEvent signal = new(false);
    private readonly Lock lifecycleGate = new();
    private double thresholdMs = DefaultThresholdMs;
    private Thread? thread;
    private LaneState state;

    /// <summary>Configures the stall threshold before a process is considered frozen for out-of-band eval.</summary>
    internal void SetThreshold(TimeSpan threshold)
    {
        if (threshold <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(threshold), "Heartbeat freeze threshold must be positive.");

        Volatile.Write(ref thresholdMs, threshold.TotalMilliseconds);
    }

    /// <summary>Starts the dormant background frozen-inspection thread.</summary>
    internal void Start()
    {
        if (Interlocked.Exchange(ref state.Started, 1) != 0)
            return;

        Volatile.Write(ref state.LastFrameTimestamp, Stopwatch.GetTimestamp());
        thread = new(Work)
        {
            IsBackground = true,
            Name = "AlvorBridge Frozen Inspection"
        };
        thread.Start();
    }

    /// <summary>Records one main-thread frame safe-point without heap allocation.</summary>
    internal void Beat()
    {
        Volatile.Write(ref state.LastFrameTimestamp, Stopwatch.GetTimestamp());
        Interlocked.Increment(ref state.FrameCount);
    }

    /// <summary>Returns a thread-safe snapshot of the heartbeat age and frozen-inspection status.</summary>
    internal BridgeHeartbeatSnapshot Snapshot()
    {
        var enabled = Volatile.Read(ref state.Started) != 0 && Volatile.Read(ref state.Disposed) == 0;
        var last = Volatile.Read(ref state.LastFrameTimestamp);
        var age = last == 0 ? 0 : Math.Round(Stopwatch.GetElapsedTime(last).TotalMilliseconds, 2);
        var frames = Volatile.Read(ref state.FrameCount);
        var limit = Volatile.Read(ref thresholdMs);

        return new(
            enabled,
            enabled && frames > 0 && age >= limit,
            frames,
            age,
            Math.Round(limit, 2),
            thread is { IsAlive: true },
            Volatile.Read(ref state.InspectionRunning) != 0);
    }

    /// <summary>Queues <paramref name="work"/> to execute on the frozen-inspection thread if the frame heartbeat has stalled.</summary>
    internal Task<BridgeEvalResult> ExecuteFrozenAsync(
        long scopeId,
        Func<BridgeEvalResult> work,
        CancellationToken cancellationToken)
    {
        var tcs = new TaskCompletionSource<BridgeEvalResult>(TaskCreationOptions.RunContinuationsAsynchronously);

        lock (lifecycleGate)
        {
            if (Volatile.Read(ref state.Disposed) != 0)
            {
                return Task.FromResult(new BridgeEvalResult(
                    "Cancelled", scopeId, [], [], 0,
                    "AlvorBridge host stopped before frozen execution.", null, null, true));
            }

            if (Volatile.Read(ref state.Started) == 0)
                Start();

            pending.Enqueue(new(scopeId, work, tcs));
            signal.Set();
        }

        return WaitWithCancellationAsync(tcs.Task, cancellationToken);
    }

    /// <summary>Stops the background inspection thread and cancels any pending frozen eval work.</summary>
    public void Dispose()
    {
        lock (lifecycleGate)
        {
            if (Interlocked.Exchange(ref state.Disposed, 1) != 0)
                return;

            signal.Set();
        }

        var stopped = thread == null
            || (thread.ManagedThreadId != Environment.CurrentManagedThreadId && thread.Join(TimeSpan.FromSeconds(1)));

        if (stopped)
            signal.Dispose();

        while (pending.TryDequeue(out var item))
        {
            item.Completion.TrySetResult(new(
                "Cancelled", item.ScopeId, [], [], 0,
                "AlvorBridge host stopped before frozen execution.", null, null, true));
        }
    }

    private void Work()
    {
        while (Volatile.Read(ref state.Disposed) == 0)
        {
            signal.WaitOne();

            if (Volatile.Read(ref state.Disposed) != 0)
                break;

            while (pending.TryDequeue(out var item))
                RunItem(item);
        }
    }

    private void RunItem(PendingFrozenWork item)
    {
        var before = Snapshot();

        if (!before.IsFrozen)
        {
            item.Completion.TrySetResult(new(
                "GameRunning", item.ScopeId, [], [], 0,
                $"Frozen eval requires a frame heartbeat at least {before.ThresholdMs:F0} ms old.", null, null, true));
            return;
        }

        Volatile.Write(ref state.InspectionRunning, 1);

        try
        {
            var recheck = Snapshot();
            var result = recheck.IsFrozen
                ? item.Work()
                : new BridgeEvalResult(
                    "GameRunning", item.ScopeId, [], [], 0,
                    "The frame heartbeat resumed before frozen eval began.", null, null, true);

            item.Completion.TrySetResult(result);
        }
        finally
        {
            Volatile.Write(ref state.InspectionRunning, 0);
        }
    }

    private static async Task<BridgeEvalResult> WaitWithCancellationAsync(
        Task<BridgeEvalResult> task,
        CancellationToken cancellationToken) =>
        await task.WaitAsync(cancellationToken);

    private readonly record struct PendingFrozenWork(
        long ScopeId,
        Func<BridgeEvalResult> Work,
        TaskCompletionSource<BridgeEvalResult> Completion);

    private struct LaneState
    {
        public long LastFrameTimestamp;
        public long FrameCount;
        public int InspectionRunning;
        public int Started;
        public int Disposed;
    }
}
