namespace AlvorKit;

/// <summary>Owns an active AlvorBridge host, log stream observer, frame telemetry recorder, and frame pump.</summary>
/// <param name="host">Loopback AlvorBridge HTTP and SSE host.</param>
/// <param name="framePump">Game-thread frame pump servicing live ECS, mutation, and framebuffer requests.</param>
/// <param name="log">Root application log mirrored into the live log stream.</param>
[Root]
public class RootBridgeScript(BridgeHost host, BridgeFramePump framePump, Log log) : Script
{
    private WindowLoop? window;
    private IAgentWindowHost? agentWindow;
    private bool renderHooked;
    private PerfState perf;

    /// <summary>Attaches a window loop so inspection drains right after rendering and frame timings exclude VSync wait.</summary>
    internal void AttachWindow(WindowLoop windowLoop) => window = windowLoop;

    /// <summary>Attaches an agent window host so UI locator and live event hooks detach cleanly on unload.</summary>
    internal void AttachAgentWindow(IAgentWindowHost hostWindow) => agentWindow = hostWindow;

    /// <inheritdoc />
    public override void Load()
    {
        perf.LastAllocBytes = GC.GetAllocatedBytesForCurrentThread();
        perf.LastFrameTicks = Stopwatch.GetTimestamp();
        perf.UpdateStartTicks = perf.LastFrameTicks;

        log.Published += OnLogPublished;
        var session = host.Start();
        log.Info("AlvorBridge {0} {1} (session {2})", session.Name, session.Url, session.SessionId);
    }

    /// <inheritdoc />
    public override void Frame(double delta)
    {
        host.BeatHeartbeat();
        var now = Stopwatch.GetTimestamp();
        perf.LastDeltaMs = delta * 1000.0;
        perf.RenderStartTicks = now;
        perf.UpdateMs = perf.UpdateStartTicks > 0
            ? Stopwatch.GetElapsedTime(perf.UpdateStartTicks, now).TotalMilliseconds
            : 0;

        if (window != null)
        {
            if (!renderHooked)
            {
                window.Render += DrainPostRender;
                window.AfterBufferSwap += MarkFrameEnd;
                renderHooked = true;
            }

            return;
        }

        RecordSample(now, 0);
        framePump.Drain();
        perf.UpdateStartTicks = Stopwatch.GetTimestamp();
    }

    /// <inheritdoc />
    public override void Unload()
    {
        log.Published -= OnLogPublished;

        if (window != null && renderHooked)
        {
            window.Render -= DrainPostRender;
            window.AfterBufferSwap -= MarkFrameEnd;
            renderHooked = false;
        }

        if (agentWindow != null)
        {
            agentWindow.SetUiLocator(null);
            agentWindow.SetLiveEventSink(null);
            agentWindow = null;
        }

        framePump.Cancel();
        host.Dispose();
    }

    private void DrainPostRender()
    {
        var now = Stopwatch.GetTimestamp();
        var renderMs = perf.RenderStartTicks > 0
            ? Stopwatch.GetElapsedTime(perf.RenderStartTicks, now).TotalMilliseconds
            : 0;

        RecordSample(now, renderMs);
        framePump.Drain();
    }

    private void MarkFrameEnd() => perf.UpdateStartTicks = Stopwatch.GetTimestamp();

    private void RecordSample(long nowTicks, double renderMs)
    {
        var frameMs = perf.LastDeltaMs > 0
            ? perf.LastDeltaMs
            : (perf.LastFrameTicks > 0 ? Stopwatch.GetElapsedTime(perf.LastFrameTicks, nowTicks).TotalMilliseconds : 0);
        perf.LastFrameTicks = nowTicks;

        var currentAlloc = GC.GetAllocatedBytesForCurrentThread();
        var allocDelta = Math.Max(0, currentAlloc - perf.LastAllocBytes);
        perf.LastAllocBytes = currentAlloc;

        host.RecordFramePerf(frameMs, perf.UpdateMs, renderMs, 0, allocDelta);
    }

    private void OnLogPublished(LogPublishedEntry entry) =>
        host.RecordLog(
            new DateTimeOffset(DateTime.SpecifyKind(entry.TimeUtc, DateTimeKind.Utc)),
            entry.Level.ToString(),
            entry.File,
            entry.Line,
            entry.Message);

    private struct PerfState
    {
        public long LastFrameTicks;
        public long UpdateStartTicks;
        public long RenderStartTicks;
        public long LastAllocBytes;
        public double LastDeltaMs;
        public double UpdateMs;
    }
}
