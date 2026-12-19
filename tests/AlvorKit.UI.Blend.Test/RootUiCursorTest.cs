namespace AlvorKit;

/// <summary>Verifies automatic cursor hiding on gamepad input, pointer wake without click lag, idle timeouts, and focus/capture safety.</summary>
[TestClass]
public class RootUiCursorTest
{
    /// <summary>Gamepad activity in menus immediately hides the cursor and clears phantom hover until pointer activity resumes.</summary>
    [TestMethod]
    public void GamepadInMenu_HidesCursorAndSuppressesHoverUntilPointerWakes()
    {
        using var h = new BlendTestHarness();
        var ui = h.Root.Get<RootUi>();
        var cursor = h.Root.Get<RootUiCursor>();
        var clicks = 0;
        var scrolls = 0;

        UiSyntax.Node(h.Ui, out var scope)
            .SizeRelativeV((1, 1))
            .IsFocusScopeV(true);
        UiSyntax.Node(scope, out var btn)
            .SizeRelativeV((0, 0))
            .SizeV((160, 48))
            .OffsetV((40, 40))
            .IsSelectableV(true)
            .IsFocusableV(true)
            .IsScrollableV(true)
            .OnClickF(() => clicks++)
            .OnScrollF(_ => scrolls++);

        MovePointer(h, (100f, 60f));
        h.Tick();
        Assert.AreEqual(CursorMode.Normal, h.Host.CursorMode);
        Assert.IsFalse(ui.Mouse.IsSuppressed);
        Assert.IsTrue(btn.IsHoveredR);

        // Gamepad D-pad immediately hides cursor and clears hover highlight on the exact same tick.
        h.Host.Gamepads[0] = new(GamepadButtons.DPadDown, default, default, 0f, 0f);
        h.Tick();
        Assert.AreEqual(CursorMode.Hidden, h.Host.CursorMode);
        Assert.IsTrue(ui.Mouse.IsSuppressed);
        Assert.IsTrue(cursor.IsHidden);
        Assert.IsTrue(cursor.IsHiddenByGamepad);
        Assert.IsFalse(btn.IsHoveredR);

        // Releasing gamepad, sub-threshold 2px jitter, and bare keyboard keys keep the cursor hidden.
        h.Host.Gamepads[0] = new(GamepadButtons.None, default, default, 0f, 0f);
        h.Tick();
        MovePointer(h, (102f, 60f));
        h.Tick();
        h.Press(Keys.F11);
        Assert.AreEqual(CursorMode.Hidden, h.Host.CursorMode);
        Assert.IsTrue(ui.Mouse.IsSuppressed);
        Assert.IsFalse(btn.IsHoveredR);

        // Moving >= 4px wakes the cursor and restores hover on the exact same tick.
        MovePointer(h, (112f, 60f));
        h.Tick();
        Assert.AreEqual(CursorMode.Normal, h.Host.CursorMode);
        Assert.IsFalse(ui.Mouse.IsSuppressed);
        Assert.IsFalse(cursor.IsHidden);
        Assert.IsFalse(cursor.IsHiddenByGamepad);
        Assert.IsTrue(btn.IsHoveredR);

        // Hide again with stick deflection, then click without moving: wake + press + click must not be swallowed.
        h.Host.Gamepads[0] = new(GamepadButtons.None, (0f, 0.8f), default, 0f, 0f);
        h.Tick();
        h.Host.Gamepads[0] = new(GamepadButtons.None, default, default, 0f, 0f);
        h.Tick();
        Assert.AreEqual(CursorMode.Hidden, h.Host.CursorMode);

        h.Host.RaiseMouseDown(MouseButton.Left);
        h.Tick();
        Assert.AreEqual(CursorMode.Normal, h.Host.CursorMode);
        Assert.IsTrue(btn.IsPressedR);
        h.Host.RaiseMouseUp(MouseButton.Left);
        h.Tick();
        Assert.AreEqual(1, clicks);

        // Hide again with trigger, then wake via scroll wheel on the same tick.
        h.Host.Gamepads[0] = new(GamepadButtons.None, default, default, 0.7f, 0f);
        h.Tick();
        h.Host.Gamepads[0] = new(GamepadButtons.None, default, default, 0f, 0f);
        h.Tick();
        Assert.AreEqual(CursorMode.Hidden, h.Host.CursorMode);

        h.Host.RaiseMouseWheel((0f, -1f));
        h.Tick();
        Assert.AreEqual(CursorMode.Normal, h.Host.CursorMode);
        Assert.AreEqual(1, scrolls);
    }

    /// <summary>Idle auto-hide applies only when enabled, reveals immediately when cleared in KBM mode, and stays hidden in gamepad mode.</summary>
    [TestMethod]
    public void IdleHide_DistinguishesKbmGameplayPauseFromGamepadPauseAndDialogs()
    {
        using var h = new BlendTestHarness();
        var cursor = h.Root.Get<RootUiCursor>();

        // KBM gameplay: hides after 1.0s idle, then immediately reappears when entering a menu (ClearIdleHide).
        cursor.SetIdleHideDelay(1.0);
        cursor.SetIdleHideDelay(1.0);
        Assert.AreEqual(1.0, cursor.IdleHideDelay);
        h.Host.RaiseUpdate(0.5);
        Assert.AreEqual(CursorMode.Normal, h.Host.CursorMode);

        h.Host.RaiseUpdate(0.6);
        Assert.AreEqual(CursorMode.Hidden, h.Host.CursorMode);
        Assert.IsTrue(cursor.IsHidden);
        Assert.IsFalse(cursor.IsHiddenByGamepad);

        cursor.ClearIdleHide();
        Assert.AreEqual(CursorMode.Normal, h.Host.CursorMode);
        Assert.IsFalse(cursor.IsHidden);

        // Gamepad gameplay: hides immediately, and ClearIdleHide (entering Pause or Home) keeps cursor hidden.
        cursor.SetIdleHideDelay(1.0);
        h.Host.Gamepads[0] = new(GamepadButtons.Start, default, default, 0f, 0f);
        h.Tick();
        h.Host.Gamepads[0] = new(GamepadButtons.None, default, default, 0f, 0f);
        Assert.AreEqual(CursorMode.Hidden, h.Host.CursorMode);

        cursor.ClearIdleHide();
        h.Tick();
        Assert.AreEqual(CursorMode.Hidden, h.Host.CursorMode);
        Assert.IsTrue(cursor.IsHiddenByGamepad);

        // Explicit Show (for native file dialogs) reveals cursor, including externally hidden mode.
        cursor.Show();
        Assert.AreEqual(CursorMode.Normal, h.Host.CursorMode);
        Assert.IsFalse(cursor.IsHidden);
        Assert.IsFalse(cursor.IsHiddenByGamepad);

        h.Root.Get<RootInput>().CursorMode = CursorMode.Hidden;
        cursor.Show();
        Assert.AreEqual(CursorMode.Normal, h.Host.CursorMode);
    }

    /// <summary>Losing focus restores the OS cursor while unfocused, re-hides on Alt-Tab return, and never clobbers captured cursor modes.</summary>
    [TestMethod]
    public void FocusLossAndExternalCapture_PreserveExpectedCursorMode()
    {
        using var h = new BlendTestHarness();
        var input = h.Root.Get<RootInput>();
        var cursor = h.Root.Get<RootUiCursor>();

        h.Host.Gamepads[0] = new(GamepadButtons.A, default, default, 0f, 0f);
        h.Tick();
        h.Host.Gamepads[0] = new(GamepadButtons.None, default, default, 0f, 0f);
        h.Tick();
        Assert.AreEqual(CursorMode.Hidden, h.Host.CursorMode);

        // Unfocused window restores Normal so cursor never vanishes over a background window.
        h.Host.IsFocused = false;
        h.Host.RaiseFocus(false);
        h.Tick();
        Assert.AreEqual(CursorMode.Normal, h.Host.CursorMode);
        Assert.IsTrue(cursor.IsHiddenByGamepad);

        // Refocusing without mouse input re-hides cleanly.
        h.Host.IsFocused = true;
        h.Host.RaiseFocus(true);
        h.Tick();
        Assert.AreEqual(CursorMode.Hidden, h.Host.CursorMode);

        // Captured / Disabled cursor mode is never overwritten by RootUiCursor.
        input.CursorMode = CursorMode.Disabled;
        h.Tick();
        Assert.AreEqual(CursorMode.Disabled, input.CursorMode);
        Assert.IsFalse(cursor.IsHidden);

        // Unfocused capture, gamepad input during capture, and Show/Release during capture never clobber capture.
        h.Host.IsFocused = false;
        h.Host.RaiseFocus(false);
        h.Tick();
        h.Host.IsFocused = true;
        h.Host.RaiseFocus(true);
        h.Host.Gamepads[0] = new(GamepadButtons.B, default, default, 0f, 0f);
        h.Tick();
        h.Host.Gamepads[0] = new(GamepadButtons.None, default, default, 0f, 0f);
        Assert.IsTrue(cursor.IsHiddenByGamepad);
        cursor.Show();
        Assert.AreEqual(CursorMode.Disabled, input.CursorMode);

        // Moving pointer while captured clears HiddenByGamepad so leaving capture shows the cursor.
        MovePointer(h, (300f, 200f));
        h.Tick();
        Assert.AreEqual(CursorMode.Disabled, input.CursorMode);

        input.CursorMode = CursorMode.Normal;
        h.Tick();
        Assert.AreEqual(CursorMode.Normal, input.CursorMode);

        Assert.ThrowsException<ArgumentOutOfRangeException>(() => cursor.SetIdleHideDelay(-0.5));
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => cursor.SetIdleHideDelay(double.NaN));
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => cursor.SetIdleHideDelay(double.PositiveInfinity));
    }

    private static void MovePointer(BlendTestHarness h, Vec2 position)
    {
        h.Host.MousePosition = position;
        h.Host.RaiseMouseMove(position);
    }
}
