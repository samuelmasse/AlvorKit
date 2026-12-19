namespace AlvorKit;

/// <summary>Runs UI input on engine ticks, manages per-surface ordered draw passes, and hosts the automatic top-most tooltip surface.</summary>
[Root]
public class RootUiScript(
    RootUi ui,
    RootUiCursor cursor,
    RootScripts scripts,
    UiTooltipHost tooltipHost,
    UiTooltipMenu tooltipMenu) : Script
{
    /// <summary>Draw order placing tooltips above all ordinary UI, dropdowns, modals, and engine diagnostic overlays.</summary>
    public const float TooltipSurfaceOrder = 100_000f;

    private readonly Dictionary<UiSurface, UiSurfaceScript> passes = [];
    private UiSurface? tooltipSurface;

    public override Vec2? DrawArea => ui.Default.Size;

    public override void Load()
    {
        ui.Surfaces.Added += AddSurface;
        ui.Surfaces.Removed += RemoveSurface;

        foreach (var surface in ui.Surfaces.Span)
        {
            if (surface != ui.Default)
                AddSurface(surface);
        }

        tooltipSurface = ui.Surfaces.Create(ResolveTooltipScale, TooltipSurfaceOrder);
        tooltipHost.Changed += RebuildTooltip;
        RebuildTooltip();
    }

    public override void Update(double delta)
    {
        cursor.Update(delta);
        ui.Update(delta);
    }

    public override void Draw() => ui.Draw(ui.Default);

    public override void Unload()
    {
        tooltipHost.Changed -= RebuildTooltip;
        tooltipSurface?.Dispose();
        tooltipSurface = null;

        ui.Surfaces.Added -= AddSurface;
        ui.Surfaces.Removed -= RemoveSurface;

        foreach (var pass in passes.Values)
            scripts.Remove(pass);

        passes.Clear();
        cursor.Release();
        ui.Mouse.Release();
        ui.Tooltip.Hide();
    }

    private float ResolveTooltipScale() => ui.Tooltip.TargetSurface?.CurrentScale ?? ui.Default.CurrentScale;

    private void RebuildTooltip()
    {
        if (tooltipSurface == null || !tooltipSurface.Root.IsAlive)
            return;

        NodesClear(tooltipSurface.Root);
        tooltipSurface.Root.Mutate().IsInputDisabledV(true);

        if (tooltipHost.CustomBuilder != null)
            tooltipHost.CustomBuilder(tooltipSurface.Root, tooltipSurface, ui.Tooltip);
        else tooltipMenu.Mount(tooltipSurface.Root, tooltipSurface);
    }

    private void AddSurface(UiSurface surface)
    {
        var pass = new UiSurfaceScript(ui, surface);
        passes.Add(surface, pass);
        scripts.Add(pass);
    }

    private void RemoveSurface(UiSurface surface)
    {
        if (passes.Remove(surface, out var pass))
            scripts.Remove(pass);
    }
}
