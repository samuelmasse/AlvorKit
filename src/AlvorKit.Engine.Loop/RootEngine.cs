namespace AlvorKit;

/// <summary>Coordinates root state, scripts, metrics, graphics frame lifecycle, and cleanup for a running game.</summary>
[Root]
[ExcludeFromCodeCoverage]
public class RootEngine(
    RootState state,
    RootCanvas canvas,
    IGraphicsSession graphics,
    RootGraphics2D graphics2D,
    RootMetrics metrics,
    RootText text,
    RootScripts scripts,
    RootShutdown shutdown,
    RootUnload unload)
{
    /// <summary>Starts metrics and prepares shutdown state before the host loop begins.</summary>
    public void Load()
    {
        metrics.Start();
        shutdown.Register();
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

        scripts.Dispatch(delta, static (script, dt) => script.Update(dt));
        state.Current.Update(delta);
    }

    /// <summary>Runs frame work, clears transient text, and triggers per-frame graphics maintenance.</summary>
    public void Frame(double delta)
    {
        if (shutdown.Started)
            return;

        scripts.Dispatch(delta, static (script, dt) => script.Frame(dt));
        state.Current.Frame(delta);
        text.Clear();
        graphics.OnFrame();

        metrics.FrameMetric.End();
        metrics.FrameMetric.Start();
    }

    /// <summary>Begins the active graphics frame, runs direct render work, and flushes two-dimensional draws.</summary>
    public void Render()
    {
        if (shutdown.Started)
            return;

        if (!graphics.BeginFrame(canvas.Size))
            return;

        scripts.Dispatch(static script => script.Render());
        state.Current.Render();
        text.Clear();
        graphics2D.Render();
    }
}
