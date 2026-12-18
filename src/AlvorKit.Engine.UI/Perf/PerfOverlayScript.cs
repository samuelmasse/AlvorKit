namespace AlvorKit;

/// <summary>Owns the dedicated top-most performance overlay UI surface and handles the rebindable <c>Engine.PerfOverlay</c> action.</summary>
[Root]
public class PerfOverlayScript(
    RootCanvas canvas,
    RootUi ui,
    RootInputActions actions,
    RootPerf perf,
    PerfOverlayOptions options,
    PerfOverlayMenu menu,
    PerfOverlayWindowControls windowControls) : Script
{
    /// <summary>Draw order placing the performance overlay above all ordinary game and menu UI surfaces.</summary>
    public const float SurfaceOrder = 10_000f;

    private UiSurface? surface;
    private DigitalAction cycleAction;

    /// <inheritdoc />
    public override void Load()
    {
        actions.DefineContext(PerfOverlayOptions.ActionContext, InputPriority.Engine);
        cycleAction = actions.DefineDigital(
            PerfOverlayOptions.ActionContext,
            PerfOverlayOptions.ActionName,
            "Performance Overlay",
            "System",
            InputPlayerRouting.AnyPlayer,
            InputActionOptions.DefaultDigital,
            options.CycleBindings);
        perf.AutoScaleGraph = options.AutoScaleGraph;
        perf.Mode = options.InitialMode;
        surface = ui.Surfaces.Create(ResolveScale, SurfaceOrder);
        menu.Create(surface.Root);
    }

    private float ResolveScale() => MathF.Max(ui.Default.CurrentScale, Math.Clamp(canvas.Size.Y / 900f, 1f, 3f));

    /// <inheritdoc />
    public override void Update(double delta)
    {
        windowControls.Update();

        if (cycleAction.IsValid && cycleAction.WasPressed)
            perf.CycleMode();
    }

    /// <inheritdoc />
    public override void Unload()
    {
        windowControls.CancelEdit();
        surface?.Dispose();
        surface = null;
    }
}
