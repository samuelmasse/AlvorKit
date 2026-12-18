namespace AlvorKit;

/// <summary>Coordinates root state, scripts, metrics, performance sampling, graphics frame lifecycle, and cleanup.</summary>
[Root]
[ExcludeFromCodeCoverage]
public class RootEngine(
    RootState state,
    RootCanvas canvas,
    RootInputActions inputActions,
    IGraphicsSession graphics,
    RootGraphics2D graphics2D,
    RootMetrics metrics,
    RootPerf perf,
    RootText text,
    RootScripts scripts,
    RootShutdown shutdown,
    RootUnload unload)
{
    private FrameTiming timing;

    /// <summary>Starts metrics and prepares shutdown state before the host loop begins.</summary>
    public void Load()
    {
        metrics.Start();
        shutdown.Register();
        timing.LastRenderEndTicks = Stopwatch.GetTimestamp();
        timing.LastAllocBytes = GC.GetAllocatedBytesForCurrentThread();
    }

    /// <summary>Unloads state, scripts, registered scopes, and graphics session after the host loop ends.</summary>
    public void Unload()
    {
        shutdown.Unregister();
        state.Current = new();

        foreach (var script in scripts.Span.ToArray().Reverse())
            scripts.Remove(script);

        unload.Run();
        graphics2D.Unload();
        graphics.Dispose();
        metrics.Stop();
    }

    /// <summary>Runs update work unless shutdown has started.</summary>
    public void Update(double delta)
    {
        if (shutdown.Started)
            return;

        var start = Stopwatch.GetTimestamp();
        inputActions.Update(delta);
        scripts.Dispatch(delta, static (script, dt) => script.Update(dt));
        state.Current.Update(delta);
        timing.PendingUpdateMs += Stopwatch.GetElapsedTime(start).TotalMilliseconds;
    }

    /// <summary>Runs frame work, clears transient text, and triggers per-frame graphics maintenance.</summary>
    public void Frame(double delta)
    {
        if (shutdown.Started)
            return;

        timing.PendingDeltaMs = delta * 1000.0;
        scripts.Dispatch(delta, static (script, dt) => script.Frame(dt));
        state.Current.Frame(delta);
        text.Clear();
        graphics.OnFrame();

        metrics.FrameMetric.End();
        metrics.FrameMetric.Start();
    }

    /// <summary>Begins the active graphics frame, runs direct render work, flushes 2D draws, and records frame telemetry.</summary>
    public void Render()
    {
        if (shutdown.Started)
            return;

        var renderStart = Stopwatch.GetTimestamp();

        if (!graphics.BeginFrame(canvas.Size))
            return;

        scripts.Dispatch(static script => script.Render());
        state.Current.Render();
        text.Clear();
        graphics2D.Render();

        RecordFramePerf(renderStart);
    }

    private void RecordFramePerf(long renderStart)
    {
        var now = Stopwatch.GetTimestamp();
        var renderMs = Stopwatch.GetElapsedTime(renderStart, now).TotalMilliseconds;
        var wallMs = timing.PendingDeltaMs > 0.0
            ? timing.PendingDeltaMs
            : Stopwatch.GetElapsedTime(timing.LastRenderEndTicks, now).TotalMilliseconds;
        timing.LastRenderEndTicks = now;

        var currentAlloc = GC.GetAllocatedBytesForCurrentThread();
        var allocDelta = Math.Max(0L, currentAlloc - timing.LastAllocBytes);
        timing.LastAllocBytes = currentAlloc;

        perf.RecordFrame(wallMs, timing.PendingUpdateMs, renderMs, allocDelta, canvas.Size);
        timing.PendingUpdateMs = 0.0;
        timing.PendingDeltaMs = 0.0;
    }

    private struct FrameTiming
    {
        public double PendingUpdateMs;
        public double PendingDeltaMs;
        public long LastRenderEndTicks;
        public long LastAllocBytes;
    }
}
