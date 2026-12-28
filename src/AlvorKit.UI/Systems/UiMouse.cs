namespace AlvorKit;

/// <summary>Dispatches pointer input across ordered UI surfaces and tracks hover and press state.</summary>
public class UiMouse
{
    private readonly Mouse mouse;
    private readonly UiFocus focus;
    private readonly UiMouseHitSearch hitSearch;

    private Vec2 position;
    private EntMut prevHovered;
    private EntMut tooltipTarget;
    private UiSurface? hoveredSurface;
    private UiSurface? tooltipSurface;
    private UiMouseButtons buttons;
    private bool suppressed;

    internal UiMouse(Mouse mouse, UiFocus focus, UiClipping clipping)
    {
        this.mouse = mouse;
        this.focus = focus;
        hitSearch = new(clipping);
    }

    /// <summary>Gets the pointer position in logical UI coordinates for the active surface.</summary>
    public Vec2 Position => position;

    /// <summary>Gets the currently hovered UI node, or default when none is hovered.</summary>
    public EntMut Hovered => prevHovered;

    /// <summary>Gets the node currently pressed with the main mouse button, or default when none is pressed.</summary>
    public EntMut Pressed => buttons.PressedMain;

    /// <summary>Gets whether the main mouse button is currently held down.</summary>
    public bool IsMainDown => mouse.IsMainDown();

    /// <summary>Gets whether the secondary mouse button is currently held down.</summary>
    public bool IsSecondaryDown => mouse.IsSecondaryDown();

    /// <summary>Gets or sets whether pointer hover, clicks, wheel dispatch, and cursor shape updates are suppressed.</summary>
    public bool IsSuppressed
    {
        get => suppressed;
        set
        {
            if (suppressed == value)
                return;

            suppressed = value;

            if (value)
            {
                ClearHovered();
                buttons.ClearPressed();
            }
        }
    }

    internal EntMut TooltipTarget => tooltipTarget;
    internal UiSurface? TooltipSurface => tooltipSurface;

    /// <summary>Clears transient hover and press state and releases the hardware cursor shape.</summary>
    public void Release()
    {
        ClearHovered();
        buttons.ClearPressed();
        mouse.CursorShape = CursorShape.Default;
    }

    internal void Hover(UiSurfaces surfaces)
    {
        if (suppressed || CursorGrabbed())
        {
            ClearHovered();
            return;
        }

        EntMut hovered = default;
        EntMut tip = default;
        UiSurface? surface = null;
        UiSurface? tipSurface = null;
        var span = surfaces.Span;

        for (var index = span.Length - 1; index >= 0; index--)
        {
            var candidate = span[index];
            var active = surfaces.Activate(candidate);
            try
            {
                position = LocalPosition(candidate);
                hovered = hitSearch.Hovered(position, candidate.Root);

                if (tipSurface is null)
                {
                    var foundTip = hitSearch.TooltipTarget(position, candidate.Root);

                    if (foundTip != default)
                    {
                        tip = foundTip;
                        tipSurface = candidate;
                    }
                }

                if (hovered != default)
                {
                    surface = candidate;
                    break;
                }
            }
            finally
            {
                surfaces.Restore(active);
            }
        }

        hoveredSurface = surface;
        tooltipTarget = tip;
        tooltipSurface = tipSurface;

        if (surface is null)
            position = LocalPosition(tipSurface ?? surfaces.Default);

        if (hovered != prevHovered)
        {
            prevHovered.IsHoveredR = false;
            hovered.IsHoveredR = true;
            prevHovered = hovered;
        }
    }

    internal void Draw()
    {
        if (suppressed)
            return;

        var pressed = buttons.PressedMain;
        var cursorNode = pressed != default && pressed.IsAlive ? pressed : prevHovered;
        mouse.CursorShape = cursorNode != default
            ? (cursorNode.CursorFV.Resolve() ?? CursorShape.Default)
            : CursorShape.Default;
    }

    internal void Update(UiSurfaces surfaces)
    {
        if (suppressed || CursorGrabbed())
        {
            buttons.Suppress(mouse);
            return;
        }

        DispatchScroll(surfaces);

        var active = hoveredSurface is null
            ? default(UiSurfaceActiveState?)
            : surfaces.Activate(hoveredSurface);
        try
        {
            buttons.Update(mouse, focus, prevHovered);
        }
        finally
        {
            if (active.HasValue)
                surfaces.Restore(active.GetValueOrDefault());
        }
    }

    private void DispatchScroll(UiSurfaces surfaces)
    {
        if (mouse.Wheel == default)
            return;

        var hoverPosition = position;
        var span = surfaces.Span;

        for (var index = span.Length - 1; index >= 0; index--)
        {
            var surface = span[index];
            var active = surfaces.Activate(surface);
            try
            {
                position = LocalPosition(surface);
                var scrolled = hitSearch.Scrolled(position, surface.Root);

                if (scrolled == default)
                    continue;

                scrolled.OnScrollFV.Resolve()?.Invoke(mouse.Wheel);
                return;
            }
            finally
            {
                surfaces.Restore(active);
                position = hoverPosition;
            }
        }
    }

    private Vec2 LocalPosition(UiSurface surface) =>
        (mouse.Position - surface.CurrentViewport.Min) / surface.CurrentScale;

    private bool CursorGrabbed() => mouse.CursorMode is CursorMode.Disabled or CursorMode.Captured;

    private void ClearHovered()
    {
        prevHovered.IsHoveredR = false;
        prevHovered = default;
        hoveredSurface = null;
        tooltipTarget = default;
        tooltipSurface = null;
    }
}
