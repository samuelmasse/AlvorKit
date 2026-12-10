namespace AlvorKit;

/// <summary>Tracks hovered tooltip targets across all UI surfaces with hover delay, warm handoff, and input suppression.</summary>
public class UiTooltip(Mouse mouse)
{
    private double showDelaySeconds = 0.35;
    private double warmWindowSeconds = 0.25;
    private bool enabled = true;
    private bool visible;
    private double hoverElapsed;
    private double warmRemaining;
    private EntMut activeTarget;
    private EntMut suppressedTarget;
    private UiSurface? activeSurface;
    private Vec2 clientPosition;

    /// <summary>Gets or sets the hover delay in seconds before showing a tooltip when cold.</summary>
    public double ShowDelaySeconds { get => showDelaySeconds; set => showDelaySeconds = Math.Max(0.0, value); }

    /// <summary>Gets or sets the grace period in seconds during which moving to another tooltip shows it immediately.</summary>
    public double WarmWindowSeconds { get => warmWindowSeconds; set => warmWindowSeconds = Math.Max(0.0, value); }

    /// <summary>Gets or sets whether tooltips are enabled for this UI runtime.</summary>
    public bool IsEnabled
    {
        get => enabled;
        set
        {
            enabled = value;

            if (!value)
                Hide();
        }
    }

    /// <summary>Gets whether a tooltip should currently be displayed.</summary>
    public bool IsVisible => visible && activeTarget != default && activeTarget.IsAlive;

    /// <summary>Gets the hovered node currently supplying the tooltip, or default when inactive.</summary>
    public EntMut Target => activeTarget;

    /// <summary>Gets the surface that owns <see cref="Target"/>, or null when inactive.</summary>
    public UiSurface? TargetSurface => activeSurface;

    /// <summary>Gets the pointer position in physical client pixels for positioning the tooltip on any surface.</summary>
    public Vec2 ClientPosition => clientPosition;

    /// <summary>Resolves the active tooltip text span without heap allocation, or empty when hidden.</summary>
    public ReadOnlySpan<char> Text => IsVisible ? activeTarget.TooltipFV.Resolve() : default;

    /// <summary>Resolves the optional swatch color for the active tooltip, or transparent when hidden.</summary>
    public Vec4 Color => IsVisible ? activeTarget.TooltipColorFV.Resolve() : default;

    /// <summary>Immediately hides any active tooltip and resets warm-handoff timers.</summary>
    public void Hide()
    {
        visible = false;
        hoverElapsed = 0.0;
        warmRemaining = 0.0;
        activeTarget = default;
        suppressedTarget = default;
        activeSurface = null;
    }

    /// <summary>Returns newline-delimited line <paramref name="index"/> from <paramref name="text"/> without allocation.</summary>
    public static ReadOnlySpan<char> SliceLine(ReadOnlySpan<char> text, int index)
    {
        var remaining = text;

        for (var i = 0; i < index; i++)
        {
            var newline = remaining.IndexOf('\n');

            if (newline < 0)
                return default;

            remaining = remaining[(newline + 1)..];
        }

        var end = remaining.IndexOf('\n');
        var line = end < 0 ? remaining : remaining[..end];
        return line.Length > 0 && line[^1] == '\r' ? line[..^1] : line;
    }

    internal void Update(double delta, EntMut target, UiSurface? surface)
    {
        var dt = Math.Max(0.0, delta);

        if (!enabled || CursorGrabbed())
        {
            Hide();
            return;
        }

        if (PointerBusy())
        {
            visible = false;
            hoverElapsed = 0.0;
            warmRemaining = 0.0;
            activeTarget = default;
            activeSurface = null;
            suppressedTarget = target;
            return;
        }

        if (target == default || !target.IsAlive || !HasTooltipText(target))
        {
            if (visible)
                warmRemaining = warmWindowSeconds;
            else if (warmRemaining > 0.0)
                warmRemaining = Math.Max(0.0, warmRemaining - dt);

            visible = false;
            hoverElapsed = 0.0;
            activeTarget = default;
            activeSurface = null;
            suppressedTarget = default;
            return;
        }

        if (target != suppressedTarget)
            suppressedTarget = default;

        if (target == suppressedTarget)
            return;

        clientPosition = mouse.Position;

        if (target != activeTarget)
        {
            var warm = visible || warmRemaining > 0.0;
            activeTarget = target;
            activeSurface = surface;
            warmRemaining = 0.0;
            visible = warm || showDelaySeconds <= 0.0;
            hoverElapsed = visible ? showDelaySeconds : 0.0;
        }
        else activeSurface = surface;

        if (!visible)
        {
            hoverElapsed += dt;

            if (hoverElapsed >= showDelaySeconds)
                visible = true;
        }
    }

    private bool CursorGrabbed() => mouse.CursorMode is CursorMode.Disabled or CursorMode.Captured;

    private bool PointerBusy() => mouse.IsMainDown() || mouse.IsSecondaryDown() || mouse.Wheel != default;

    private static bool HasTooltipText(EntMut node) => node.TooltipFV.IsSet && !node.TooltipFV.Resolve().IsEmpty;
}
