namespace AlvorKit;

/// <summary>Owns the dedicated top-most performance overlay UI surface and handles density-cycle hotkey input.</summary>
[Root]
public class PerfOverlayScript(
    RootCanvas canvas,
    RootUi ui,
    RootKeyboard keyboard,
    RootPerf perf,
    PerfOverlayOptions options,
    PerfOverlayMenu menu,
    PerfOverlayWindowControls windowControls) : Script
{
    /// <summary>Draw order placing the performance overlay above all ordinary game and menu UI surfaces.</summary>
    public const float SurfaceOrder = 10_000f;

    private UiSurface? surface;

    /// <inheritdoc />
    public override void Load()
    {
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

        if (windowControls.IsEditing || ui.Focus.IsEditingText || perf.IsCapturingInput || perf.SuppressHotkey
            || options.CycleKey == Keys.Unknown)
            return;

        if (!keyboard.IsKeyPressed(options.CycleKey))
            return;

        if (!ModifiersMatch())
            return;

        perf.CycleMode();
    }

    /// <inheritdoc />
    public override void Unload()
    {
        surface?.Dispose();
        surface = null;
    }

    private bool ModifiersMatch()
    {
        var shift = keyboard.IsKeyDown(Keys.LeftShift) || keyboard.IsKeyDown(Keys.RightShift);
        var ctrl = keyboard.IsKeyDown(Keys.LeftControl) || keyboard.IsKeyDown(Keys.RightControl);
        var alt = keyboard.IsKeyDown(Keys.LeftAlt) || keyboard.IsKeyDown(Keys.RightAlt);
        return shift == options.RequireShift && ctrl == options.RequireControl && alt == options.RequireAlt;
    }
}
