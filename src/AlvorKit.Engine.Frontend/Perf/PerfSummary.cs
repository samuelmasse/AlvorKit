namespace AlvorKit;

/// <summary>Aggregated rolling frame-rate, percentile, CPU, allocation, and GC snapshot computed by <see cref="RootPerf"/>.</summary>
/// <param name="Fps">Short-window recent frames per second.</param>
/// <param name="AvgFps">Mean frames per second across the retained history window.</param>
/// <param name="OnePercentLowFps">1% low frames per second derived from the 99th-percentile frame duration.</param>
/// <param name="InstantMs">Short-window recent frame duration in milliseconds.</param>
/// <param name="AvgMs">Mean frame duration across the history window in milliseconds.</param>
/// <param name="MinMs">Shortest frame duration in the history window in milliseconds.</param>
/// <param name="MaxMs">Longest frame duration in the history window in milliseconds.</param>
/// <param name="OnePercentLowMs">99th-percentile frame duration in milliseconds.</param>
/// <param name="JitterMs">Frame-time spread (<c>p95 - p50</c>) in milliseconds.</param>
/// <param name="CpuMs">Smoothed total CPU work (update plus render, excluding swap wait) in milliseconds.</param>
/// <param name="UpdateMs">Smoothed update-phase CPU duration in milliseconds.</param>
/// <param name="RenderMs">Smoothed render-phase CPU duration in milliseconds.</param>
/// <param name="AvgAllocBytes">Mean main-thread managed bytes allocated per frame across the window.</param>
/// <param name="Gen0">Cumulative Gen-0 garbage collections since process start.</param>
/// <param name="Gen1">Cumulative Gen-1 garbage collections since process start.</param>
/// <param name="Gen2">Cumulative Gen-2 garbage collections since process start.</param>
/// <param name="HeapMb">Approximate current managed heap size in megabytes.</param>
/// <param name="Viewport">Most recently observed physical framebuffer dimensions.</param>
/// <param name="GraphCeilingMs">Active Y-axis ceiling in milliseconds for the frame-time graph.</param>
/// <param name="SampleCount">Number of valid samples in the rolling window.</param>
public readonly record struct PerfSummary(
    float Fps,
    float AvgFps,
    float OnePercentLowFps,
    float InstantMs,
    float AvgMs,
    float MinMs,
    float MaxMs,
    float OnePercentLowMs,
    float JitterMs,
    float CpuMs,
    float UpdateMs,
    float RenderMs,
    float AvgAllocBytes,
    int Gen0,
    int Gen1,
    int Gen2,
    float HeapMb,
    Vec2u Viewport,
    float GraphCeilingMs,
    int SampleCount);
