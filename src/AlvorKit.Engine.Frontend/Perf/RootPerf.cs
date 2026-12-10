namespace AlvorKit;

/// <summary>Root-scoped zero-allocation rolling frame-time, CPU, allocation, and GC telemetry service.</summary>
[Root]
public class RootPerf
{
    /// <summary>Number of recent frames retained for rolling percentile calculations and live graphing.</summary>
    public const int HistoryLength = 180;

    /// <summary>Bit flag indicating a Gen-0 garbage collection occurred on a recorded frame.</summary>
    public const byte GcFlagGen0 = 1;
    /// <summary>Bit flag indicating a Gen-1 garbage collection occurred on a recorded frame.</summary>
    public const byte GcFlagGen1 = 2;
    /// <summary>Bit flag indicating a Gen-2 garbage collection occurred on a recorded frame.</summary>
    public const byte GcFlagGen2 = 4;

    private static readonly long SummaryCadenceTicks = Stopwatch.Frequency / 10;

    private readonly List<IPerfSection> sections = [];
    private readonly PerfRowBuffer rows = new();
    private readonly float[] frameMs = new float[HistoryLength];
    private readonly float[] cpuMs = new float[HistoryLength];
    private readonly long[] allocBytes = new long[HistoryLength];
    private readonly byte[] gcFlags = new byte[HistoryLength];
    private readonly float[] sortScratch = new float[HistoryLength];
    private PerfState state = new()
    {
        AutoScaleGraph = true,
        LastGen0 = GC.CollectionCount(0),
        LastGen1 = GC.CollectionCount(1),
        LastGen2 = GC.CollectionCount(2),
    };

    /// <summary>Gets or sets the active overlay display mode.</summary>
    public PerfOverlayMode Mode
    {
        get => state.Mode;
        set
        {
            state.Mode = value;

            if (value != PerfOverlayMode.Off && state.Dirty)
                RecomputeSummary(Stopwatch.GetTimestamp());
        }
    }

    /// <summary>Gets whether any performance overlay mode is currently visible.</summary>
    public bool IsVisible => state.Mode != PerfOverlayMode.Off;

    /// <summary>Gets or sets whether the frame-time graph Y-axis scales dynamically to recent frame times.</summary>
    public bool AutoScaleGraph { get => state.AutoScaleGraph; set { state.AutoScaleGraph = value; state.Dirty = true; } }

    /// <summary>Gets or sets whether game input states (such as text chat) temporarily suppress the overlay cycle hotkey.</summary>
    public bool SuppressHotkey { get => state.SuppressHotkey; set => state.SuppressHotkey = value; }
    /// <summary>Gets or sets whether an interactive overlay input control is currently capturing keyboard input.</summary>
    public bool IsCapturingInput { get => state.IsCapturingInput; set => state.IsCapturingInput = value; }
    /// <summary>Gets the number of recorded frame samples currently stored in the rolling ring buffer.</summary>
    public int SampleCount => state.Count;
    /// <summary>Gets the ring buffer write-head index (next slot to overwrite).</summary>
    public int HeadIndex => state.Head;
    /// <summary>Gets the rolling ring buffer of wall-clock frame durations in milliseconds.</summary>
    public ReadOnlySpan<float> FrameHistory => frameMs;
    /// <summary>Gets the rolling ring buffer of CPU work (update plus render) durations in milliseconds.</summary>
    public ReadOnlySpan<float> CpuHistory => cpuMs;
    /// <summary>Gets the rolling ring buffer of per-frame GC generation bitmasks.</summary>
    public ReadOnlySpan<byte> GcHistory => gcFlags;
    /// <summary>Gets the pooled buffer containing the latest game-contributed rows and micro badge.</summary>
    public PerfRowBuffer Rows => rows;

    /// <summary>Gets the latest aggregated performance summary, updating lazily when hidden and at 10 Hz when visible.</summary>
    public PerfSummary Summary
    {
        get
        {
            if (state.Dirty && (state.Mode == PerfOverlayMode.Off || state.LastSummary == 0))
                RecomputeSummary(Stopwatch.GetTimestamp());

            return state.Summary;
        }
    }

    /// <summary>Cycles the active overlay density mode (<c>Off -&gt; Micro -&gt; Compact -&gt; Off</c>).</summary>
    public void CycleMode() => Mode = state.Mode switch
    {
        PerfOverlayMode.Off => PerfOverlayMode.Micro,
        PerfOverlayMode.Micro => PerfOverlayMode.Compact,
        _ => PerfOverlayMode.Off,
    };

    /// <summary>Registers a scoped game telemetry provider if not already attached.</summary>
    public void AddSection(IPerfSection section)
    {
        ArgumentNullException.ThrowIfNull(section);

        if (!sections.Contains(section))
        {
            sections.Add(section);
            state.Dirty = true;

            if (state.Mode != PerfOverlayMode.Off)
                state.LastSummary = 0;
        }
    }

    /// <summary>Removes a previously registered game telemetry provider.</summary>
    public void RemoveSection(IPerfSection section)
    {
        if (sections.Remove(section))
        {
            state.Dirty = true;

            if (state.Mode != PerfOverlayMode.Off)
                state.LastSummary = 0;
        }
    }

    /// <summary>Records one completed frame sample into the rolling ring buffer without heap allocations.</summary>
    public void RecordFrame(double wallMs, double updateMs, double renderMs, long frameAllocBytes, Vec2u viewport)
    {
        var g0 = GC.CollectionCount(0);
        var g1 = GC.CollectionCount(1);
        var g2 = GC.CollectionCount(2);
        byte gcMask = 0;
        if (g0 > state.LastGen0) gcMask |= GcFlagGen0;
        if (g1 > state.LastGen1) gcMask |= GcFlagGen1;
        if (g2 > state.LastGen2) gcMask |= GcFlagGen2;
        state.LastGen0 = g0;
        state.LastGen1 = g1;
        state.LastGen2 = g2;

        var clampedWall = Math.Clamp((float)wallMs, 0.05f, 250f);
        var clampedUpd = Math.Clamp((float)updateMs, 0f, 250f);
        var clampedRnd = Math.Clamp((float)renderMs, 0f, 250f);
        var cpu = Math.Clamp(clampedUpd + clampedRnd, 0.01f, 250f);
        var slot = state.Head;

        frameMs[slot] = clampedWall;
        cpuMs[slot] = cpu;
        allocBytes[slot] = Math.Max(0L, frameAllocBytes);
        gcFlags[slot] = gcMask;
        state.Head = (slot + 1) % HistoryLength;

        if (state.Count < HistoryLength)
            state.Count++;

        state.UpdateMs = Smooth(state.UpdateMs, clampedUpd);
        state.RenderMs = Smooth(state.RenderMs, clampedRnd);
        state.CpuTotalMs = Smooth(state.CpuTotalMs, cpu);
        state.Viewport = viewport;
        state.Dirty = true;

        var now = Stopwatch.GetTimestamp();

        if (state.Mode != PerfOverlayMode.Off && (state.LastSummary == 0 || now - state.LastSummary >= SummaryCadenceTicks))
            RecomputeSummary(now);
    }

    /// <summary>Computes the stepped Y-axis ceiling in milliseconds for <paramref name="maxFrameMs"/>.</summary>
    public static float ComputeGraphCeiling(float maxFrameMs, bool autoScale)
    {
        if (!autoScale) return 50f;
        if (maxFrameMs <= 7.5f) return 8.33f;
        if (maxFrameMs <= 15.5f) return 16.67f;
        if (maxFrameMs <= 31f) return 33.33f;
        return maxFrameMs <= 48f ? 50f : 100f;
    }

    private void RecomputeSummary(long now)
    {
        state.Dirty = false;
        state.LastSummary = now;
        rows.Clear();

        for (var i = 0; i < sections.Count; i++)
            sections[i].WriteRows(rows);

        var n = state.Count;

        if (n == 0)
            return;

        var sumFrame = 0f;
        long sumAlloc = 0;
        var min = float.MaxValue;
        var max = 0f;
        var scratch = sortScratch.AsSpan(0, n);

        for (var i = 0; i < n; i++)
        {
            var v = frameMs[i];
            scratch[i] = v;
            sumFrame += v;
            sumAlloc += allocBytes[i];
            if (v < min) min = v;
            if (v > max) max = v;
        }

        scratch.Sort();
        var avg = sumFrame / n;
        var p50 = scratch[n / 2];
        var p95 = scratch[Math.Min(n - 1, (int)(n * 0.95f))];
        var p99 = scratch[Math.Min(n - 1, (int)(n * 0.99f))];
        var recent = ComputeRecentAvg(Math.Min(12, n));
        var ceiling = ComputeGraphCeiling(max, state.AutoScaleGraph);
        state.Summary = new(
            recent > 0.01f ? 1000f / recent : 0f,
            avg > 0.01f ? 1000f / avg : 0f,
            p99 > 0.01f ? 1000f / p99 : 0f,
            recent, avg, min, max, p99, MathF.Max(0f, p95 - p50),
            state.CpuTotalMs, state.UpdateMs, state.RenderMs,
            (float)sumAlloc / n, state.LastGen0, state.LastGen1, state.LastGen2,
            GC.GetTotalMemory(false) / (1024f * 1024f), state.Viewport, ceiling, n);
    }

    private float ComputeRecentAvg(int window)
    {
        var sum = 0f;

        for (var i = 0; i < window; i++)
            sum += frameMs[(state.Head - 1 - i + HistoryLength) % HistoryLength];

        return sum / Math.Max(1, window);
    }

    private static float Smooth(float prev, float sample) => prev <= 0f ? sample : prev * 0.85f + sample * 0.15f;

    private struct PerfState
    {
        public PerfOverlayMode Mode;
        public bool AutoScaleGraph;
        public bool SuppressHotkey;
        public bool IsCapturingInput;
        public bool Dirty;
        public int Head;
        public int Count;
        public int LastGen0;
        public int LastGen1;
        public int LastGen2;
        public long LastSummary;
        public float UpdateMs;
        public float RenderMs;
        public float CpuTotalMs;
        public Vec2u Viewport;
        public PerfSummary Summary;
    }
}
