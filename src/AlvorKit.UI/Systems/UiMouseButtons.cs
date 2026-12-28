namespace AlvorKit;

/// <summary>Tracks main and secondary pointer press, release, click, and double-click dispatch for <see cref="UiMouse"/>.</summary>
internal struct UiMouseButtons
{
    private const long DoubleClickMs = 500;

    private EntMut pressedMain;
    private EntMut pressedSecondary;
    private EntMut lastClickTarget;
    private long lastClickTicks;
    private bool prevMainDown;
    private bool prevSecondaryDown;

    /// <summary>Gets the node currently pressed by the main mouse button, or default when none is pressed.</summary>
    internal readonly EntMut PressedMain => pressedMain;

    /// <summary>Clears any active pressed flags without firing click callbacks.</summary>
    internal void ClearPressed()
    {
        pressedMain.IsPressedR = false;
        pressedMain = default;
        pressedSecondary.IsSecondaryPressedR = false;
        pressedSecondary = default;
    }

    /// <summary>Synchronizes previous button state while pointer dispatch is suppressed or grabbed.</summary>
    internal void Suppress(Mouse mouse)
    {
        ClearPressed();
        prevMainDown = mouse.IsMainDown();
        prevSecondaryDown = mouse.IsSecondaryDown();
    }

    /// <summary>Advances main and secondary button edge transitions against <paramref name="hovered"/>.</summary>
    internal void Update(Mouse mouse, UiFocus focus, EntMut hovered)
    {
        UpdateButton(focus, hovered, mouse.IsMainDown(), ref prevMainDown, ref pressedMain, false);
        UpdateButton(focus, hovered, mouse.IsSecondaryDown(), ref prevSecondaryDown, ref pressedSecondary, true);
    }

    private void UpdateButton(
        UiFocus focus,
        EntMut hovered,
        bool down,
        ref bool wasDown,
        ref EntMut pressed,
        bool secondary)
    {
        if (down)
        {
            if (!wasDown)
            {
                pressed = hovered;

                if (pressed != default)
                {
                    if (secondary)
                        OnRightPress(pressed);
                    else OnLeftPress(focus, pressed);
                }
            }

            wasDown = true;
            return;
        }

        if (wasDown && pressed != default && pressed == hovered)
        {
            if (secondary)
                OnRightClick(pressed);
            else OnLeftClick(pressed);
        }

        if (secondary)
            pressed.IsSecondaryPressedR = false;
        else pressed.IsPressedR = false;

        pressed = default;
        wasDown = false;
    }

    private static void OnLeftPress(UiFocus focus, EntMut ent)
    {
        if (!InputEnabled(ent))
            return;

        if (ent.IsFocusableFV.Resolve() || ent.IsSilentFocusableFV.Resolve())
            focus.Focus(ent, false);

        if (!InputEnabled(ent))
            return;

        ent.IsPressedR = true;
        ent.OnPressFV.Resolve()?.Invoke();
    }

    private void OnLeftClick(EntMut ent)
    {
        if (!InputEnabled(ent))
            return;

        var now = Environment.TickCount64;

        if (lastClickTarget == ent && now - lastClickTicks <= DoubleClickMs && ent.OnDoubleClickFV.Resolve() != null)
        {
            ent.OnDoubleClickFV.Resolve()?.Invoke();
            lastClickTarget = default;
            lastClickTicks = 0;
            return;
        }

        ent.OnClickFV.Resolve()?.Invoke();
        lastClickTarget = ent;
        lastClickTicks = now;
    }

    private static void OnRightPress(EntMut ent)
    {
        if (!InputEnabled(ent))
            return;

        ent.IsSecondaryPressedR = true;
        ent.OnSecondaryPressFV.Resolve()?.Invoke();
    }

    private static void OnRightClick(EntMut ent)
    {
        if (InputEnabled(ent))
            ent.OnSecondaryClickFV.Resolve()?.Invoke();
    }

    private static bool InputEnabled(EntMut node) => UiTree.IsActive(node) && !node.IsInputDisabledFV.Resolve();
}
