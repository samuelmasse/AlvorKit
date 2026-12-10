namespace AlvorKit;

/// <summary>Dispatches pointer input across ordered UI surfaces and tracks hover and press state.</summary>
public class UiMouse
{
    private const long DoubleClickMs = 500;

    private readonly Mouse mouse;
    private readonly UiFocus focus;
    private readonly UiMouseHitSearch hitSearch;

    private Vec2 position;
    private EntMut prevHovered;
    private EntMut tooltipTarget;
    private EntMut pressedMain;
    private EntMut pressedSecondary;
    private UiSurface? hoveredSurface;
    private UiSurface? tooltipSurface;
    private bool prevMainDown;
    private bool prevSecondaryDown;
    private EntMut lastClickTarget;
    private long lastClickTicks;

    internal UiMouse(Mouse mouse, UiFocus focus, UiClipping clipping)
    {
        this.mouse = mouse;
        this.focus = focus;
        hitSearch = new(clipping);
    }

    public Vec2 Position => position;
    public EntMut Hovered => prevHovered;
    internal EntMut TooltipTarget => tooltipTarget;
    internal UiSurface? TooltipSurface => tooltipSurface;

    internal void Hover(UiSurfaces surfaces)
    {
        if (CursorGrabbed())
        {
            ClearHovered();
            return;
        }

        var hovered = default(EntMut);
        var tip = default(EntMut);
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
        mouse.CursorShape = prevHovered != default
            ? (prevHovered.CursorFV.Resolve() ?? CursorShape.Default)
            : CursorShape.Default;
    }

    /// <summary>Clears transient hover and press state and releases the hardware cursor shape.</summary>
    public void Release()
    {
        ClearHovered();
        ClearPressed();
        mouse.CursorShape = CursorShape.Default;
    }

    internal void Update(UiSurfaces surfaces)
    {
        if (CursorGrabbed())
        {
            ClearPressed();
            prevMainDown = mouse.IsMainDown();
            prevSecondaryDown = mouse.IsSecondaryDown();
            return;
        }

        DispatchScroll(surfaces);

        var active = hoveredSurface is null
            ? default(UiSurfaceActiveState?)
            : surfaces.Activate(hoveredSurface);
        try
        {
            UpdateButton(mouse.IsMainDown(), ref prevMainDown, ref pressedMain, false);
            UpdateButton(mouse.IsSecondaryDown(), ref prevSecondaryDown, ref pressedSecondary, true);
        }
        finally
        {
            if (active.HasValue)
                surfaces.Restore(active.GetValueOrDefault());
        }
    }

    private void UpdateButton(bool down, ref bool wasDown, ref EntMut pressed, bool secondary)
    {
        if (down)
        {
            if (!wasDown)
            {
                pressed = prevHovered;
                if (pressed != default)
                {
                    if (secondary) OnRightPress(pressed);
                    else OnLeftPress(pressed);
                }
            }

            wasDown = true;
            return;
        }

        if (wasDown && pressed != default && pressed == prevHovered)
        {
            if (secondary) OnRightClick(pressed);
            else OnLeftClick(pressed);
        }

        if (secondary) pressed.IsSecondaryPressedR = false;
        else pressed.IsPressedR = false;
        pressed = default;
        wasDown = false;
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

    private Vec2 LocalPosition(UiSurface surface) => (mouse.Position - surface.CurrentViewport.Min) / surface.CurrentScale;

    private void OnLeftPress(EntMut e)
    {
        if (!InputEnabled(e)) return;
        if (e.IsFocusableFV.Resolve() || e.IsSilentFocusableFV.Resolve()) focus.Focus(e, false);
        if (!InputEnabled(e)) return;
        e.IsPressedR = true;
        e.OnPressFV.Resolve()?.Invoke();
    }

    private void OnLeftClick(EntMut e)
    {
        if (!InputEnabled(e)) return;
        var now = Environment.TickCount64;

        if (lastClickTarget == e && now - lastClickTicks <= DoubleClickMs && e.OnDoubleClickFV.Resolve() != null)
        {
            e.OnDoubleClickFV.Resolve()?.Invoke();
            lastClickTarget = default;
            lastClickTicks = 0;
            return;
        }

        e.OnClickFV.Resolve()?.Invoke();
        lastClickTarget = e;
        lastClickTicks = now;
    }

    private void OnRightPress(EntMut e)
    {
        if (!InputEnabled(e)) return;
        e.IsSecondaryPressedR = true;
        e.OnSecondaryPressFV.Resolve()?.Invoke();
    }

    private void OnRightClick(EntMut e)
    {
        if (InputEnabled(e))
            e.OnSecondaryClickFV.Resolve()?.Invoke();
    }

    private bool InputEnabled(EntMut n) => UiTree.IsActive(n) && !n.IsInputDisabledFV.Resolve();

    private bool CursorGrabbed() => mouse.CursorMode is CursorMode.Disabled or CursorMode.Captured;

    private void ClearHovered()
    {
        prevHovered.IsHoveredR = false;
        prevHovered = default;
        hoveredSurface = null;
        tooltipTarget = default;
        tooltipSurface = null;
    }

    private void ClearPressed()
    {
        pressedMain.IsPressedR = false;
        pressedMain = default;
        pressedSecondary.IsSecondaryPressedR = false;
        pressedSecondary = default;
    }
}
