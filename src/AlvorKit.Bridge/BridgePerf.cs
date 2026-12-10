namespace AlvorKit;

/// <summary>One captured frame-timing and GC sample recorded by the host.</summary>
/// <param name="FrameIndex">Monotonic frame sequence number.</param>
/// <param name="TimestampMs">Elapsed milliseconds since the perf tracker started.</param>
/// <param name="FrameMs">Total wall-clock frame duration in milliseconds.</param>
/// <param name="UpdateMs">Simulation and update duration in milliseconds.</param>
/// <param name="RenderMs">Rendering duration in milliseconds.</param>
/// <param name="AudioMs">Audio processing duration in milliseconds.</param>
/// <param name="Gen0">Gen-0 GC collections observed since the previous frame.</param>
/// <param name="Gen1">Gen-1 GC collections observed since the previous frame.</param>
/// <param name="Gen2">Gen-2 GC collections observed since the previous frame.</param>
/// <param name="ManagedBytes">Approximate managed heap size in bytes.</param>
/// <param name="AllocBytes">Managed bytes allocated on the main thread during this frame.</param>
public record BridgePerfSample(
    long FrameIndex,
    double TimestampMs,
    double FrameMs,
    double UpdateMs,
    double RenderMs,
    double AudioMs,
    int Gen0,
    int Gen1,
    int Gen2,
    long ManagedBytes,
    long AllocBytes);

/// <summary>Aggregated summary statistics across the retained frame-timing window.</summary>
/// <param name="Fps">Average frames per second across the window.</param>
/// <param name="AvgFrameMs">Mean total frame time in milliseconds.</param>
/// <param name="P95FrameMs">95th-percentile frame time in milliseconds.</param>
/// <param name="MaxFrameMs">Worst frame time in the window in milliseconds.</param>
/// <param name="AvgUpdateMs">Mean update duration in milliseconds.</param>
/// <param name="AvgRenderMs">Mean render duration in milliseconds.</param>
/// <param name="AvgAudioMs">Mean audio duration in milliseconds.</param>
/// <param name="Gen0Total">Total Gen-0 collections observed in the window.</param>
/// <param name="Gen1Total">Total Gen-1 collections observed in the window.</param>
/// <param name="Gen2Total">Total Gen-2 collections observed in the window.</param>
/// <param name="ManagedBytes">Latest managed heap size in bytes.</param>
/// <param name="AvgAllocKb">Mean main-thread allocation per frame in kilobytes.</param>
public record BridgePerfSummary(
    double Fps,
    double AvgFrameMs,
    double P95FrameMs,
    double MaxFrameMs,
    double AvgUpdateMs,
    double AvgRenderMs,
    double AvgAudioMs,
    int Gen0Total,
    int Gen1Total,
    int Gen2Total,
    long ManagedBytes,
    double AvgAllocKb);

/// <summary>Response returned by <c>GET /api/perf</c>.</summary>
/// <param name="Capacity">Maximum number of frame samples retained.</param>
/// <param name="SampleCount">Number of samples currently stored.</param>
/// <param name="Summary">Aggregated frame and GC statistics.</param>
/// <param name="Extra">Optional game-specific performance counters.</param>
/// <param name="Samples">Chronological rolling frame samples.</param>
public record BridgePerfSnapshot(
    int Capacity,
    int SampleCount,
    BridgePerfSummary Summary,
    Dictionary<string, object?>? Extra,
    BridgePerfSample[] Samples);

/// <summary>Optional provider appending game-specific runtime metrics to <c>GET /api/perf</c>.</summary>
public interface IBridgePerfProvider
{
    /// <summary>Populates <paramref name="extra"/> with key-value runtime counters on the frame thread.</summary>
    void CollectExtra(Dictionary<string, object?> extra);
}

/// <summary>Thread-safe bounded rolling frame-timing and GC sample ring buffer.</summary>
/// <param name="capacity">Maximum number of recent frames retained.</param>
internal class BridgePerfTracker(int capacity)
{
    /// <summary>Default rolling history window in frames.</summary>
    internal const int DefaultCapacity = 300;

    private readonly Lock gate = new();
    private readonly BridgePerfSample[] ring = new BridgePerfSample[ValidateCapacity(capacity)];
    private readonly long startTicks = Stopwatch.GetTimestamp();
    private long frameIndex;
    private int count;
    private int lastGen0 = GC.CollectionCount(0);
    private int lastGen1 = GC.CollectionCount(1);
    private int lastGen2 = GC.CollectionCount(2);

    /// <summary>Creates a perf tracker using <see cref="DefaultCapacity"/>.</summary>
    internal BridgePerfTracker() : this(DefaultCapacity) { }

    /// <summary>Records one completed frame sample into the rolling ring buffer.</summary>
    internal void RecordFrame(double frameMs, double updateMs, double renderMs, double audioMs, long allocBytes)
    {
        var g0 = GC.CollectionCount(0);
        var g1 = GC.CollectionCount(1);
        var g2 = GC.CollectionCount(2);
        var managed = GC.GetTotalMemory(false);
        var timestampMs = Math.Round(Stopwatch.GetElapsedTime(startTicks).TotalMilliseconds, 1);

        lock (gate)
        {
            var d0 = Math.Max(0, g0 - lastGen0);
            var d1 = Math.Max(0, g1 - lastGen1);
            var d2 = Math.Max(0, g2 - lastGen2);
            lastGen0 = g0;
            lastGen1 = g1;
            lastGen2 = g2;

            var seq = ++frameIndex;
            ring[(seq - 1) % ring.Length] = new(
                seq,
                timestampMs,
                Math.Round(frameMs, 3),
                Math.Round(updateMs, 3),
                Math.Round(renderMs, 3),
                Math.Round(audioMs, 3),
                d0,
                d1,
                d2,
                managed,
                Math.Max(0, allocBytes));

            if (count < ring.Length)
                count++;
        }
    }

    /// <summary>Builds a wire-safe snapshot of rolling frame statistics and recent samples.</summary>
    internal BridgePerfSnapshot Snapshot(Dictionary<string, object?>? extra)
    {
        BridgePerfSample[] samples;

        lock (gate)
        {
            if (count == 0)
            {
                var empty = new BridgePerfSummary(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, GC.GetTotalMemory(false), 0);
                return new(ring.Length, 0, empty, extra is { Count: > 0 } ? extra : null, []);
            }

            samples = new BridgePerfSample[count];
            var oldest = frameIndex - count + 1;

            for (var i = 0; i < count; i++)
                samples[i] = ring[(oldest + i - 1) % ring.Length];
        }

        return new(ring.Length, samples.Length, Summarize(samples), extra is { Count: > 0 } ? extra : null, samples);
    }

    private static BridgePerfSummary Summarize(BridgePerfSample[] samples)
    {
        var frameTimes = new double[samples.Length];
        double sumFrame = 0, sumUpdate = 0, sumRender = 0, sumAudio = 0, maxFrame = 0;
        long sumAlloc = 0;
        int g0 = 0, g1 = 0, g2 = 0;

        for (var i = 0; i < samples.Length; i++)
        {
            var s = samples[i];
            frameTimes[i] = s.FrameMs;
            sumFrame += s.FrameMs;
            sumUpdate += s.UpdateMs;
            sumRender += s.RenderMs;
            sumAudio += s.AudioMs;
            if (s.FrameMs > maxFrame)
                maxFrame = s.FrameMs;
            g0 += s.Gen0;
            g1 += s.Gen1;
            g2 += s.Gen2;
            sumAlloc += s.AllocBytes;
        }

        frameTimes.AsSpan().Sort();
        var p95Index = Math.Min(frameTimes.Length - 1, (int)Math.Ceiling(frameTimes.Length * 0.95) - 1);
        var avgFrame = sumFrame / samples.Length;
        var fps = avgFrame > 0.0001 ? 1000.0 / avgFrame : 0;

        return new(
            Math.Round(fps, 1),
            Math.Round(avgFrame, 3),
            Math.Round(frameTimes[Math.Max(0, p95Index)], 3),
            Math.Round(maxFrame, 3),
            Math.Round(sumUpdate / samples.Length, 3),
            Math.Round(sumRender / samples.Length, 3),
            Math.Round(sumAudio / samples.Length, 3),
            g0,
            g1,
            g2,
            samples[^1].ManagedBytes,
            Math.Round(sumAlloc / (samples.Length * 1024.0), 2));
    }

    private static int ValidateCapacity(int capacity) =>
        capacity > 0 ? capacity : throw new ArgumentOutOfRangeException(nameof(capacity), "Perf capacity must be positive.");
}
