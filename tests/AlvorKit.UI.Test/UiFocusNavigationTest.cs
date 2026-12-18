namespace AlvorKit;

/// <summary>Verifies focus scopes, Tab/Shift+Tab, 2D arrow navigation, Enter activation, and mouse suppression.</summary>
[TestClass]
public class UiFocusNavigationTest
{
    /// <summary>Tab and Shift+Tab wrap cleanly within an active focus scope, including single-control scopes.</summary>
    [TestMethod]
    public void TabAndShiftTab_WrapWithinScopeAndSingleControl()
    {
        using var h = new UiTestHarness();
        UiSyntax.Node(h.Ui, out var scope)
            .SizeRelativeV((1, 1))
            .IsFocusScopeV(true);
        UiSyntax.Node(scope, out var a).SizeRelativeV((0, 0)).SizeV((100, 30)).OffsetV((20, 20)).IsFocusableV(true);
        UiSyntax.Node(scope, out var b).SizeRelativeV((0, 0)).SizeV((100, 30)).OffsetV((20, 60)).IsFocusableV(true);
        h.Frame();

        PressKey(h, Keys.Tab);
        Assert.IsTrue(h.Focus.IsKeyboardFocused(a));

        PressKey(h, Keys.Tab);
        Assert.IsTrue(h.Focus.IsKeyboardFocused(b));

        PressKey(h, Keys.Tab);
        Assert.IsTrue(h.Focus.IsKeyboardFocused(a));

        h.Host.RaiseKeyDown(Keys.LeftShift);
        PressKey(h, Keys.Tab);
        h.Host.RaiseKeyUp(Keys.LeftShift);
        Assert.IsTrue(h.Focus.IsKeyboardFocused(b));

        b.Mutate().IsDisabledV(true);
        h.Frame();
        PressKey(h, Keys.Tab);
        Assert.IsTrue(h.Focus.IsKeyboardFocused(a));
    }

    /// <summary>Topmost focus scope traps keyboard navigation away from background controls.</summary>
    [TestMethod]
    public void FocusScope_TrapsNavigationInsideTopmostModal()
    {
        using var h = new UiTestHarness();
        UiSyntax.Node(h.Ui, out var bgButton)
            .SizeRelativeV((0, 0))
            .SizeV((100, 30))
            .OffsetV((10, 10))
            .IsFocusableV(true);
        UiSyntax.Node(h.Ui, out var modal)
            .SizeRelativeV((1, 1))
            .IsFocusScopeV(true);
        UiSyntax.Node(modal, out var modalButton)
            .SizeRelativeV((0, 0))
            .SizeV((100, 30))
            .OffsetV((10, 60))
            .IsFocusableV(true);
        h.Frame();

        PressKey(h, Keys.Tab);
        Assert.IsTrue(h.Focus.IsKeyboardFocused(modalButton));
        Assert.IsFalse(bgButton.IsFocusedR);

        PressKey(h, Keys.Tab);
        Assert.IsTrue(h.Focus.IsKeyboardFocused(modalButton));
    }

    /// <summary>Arrows navigate 2D rows with adjacent-row priority, vertical wrap, horizontal clamp, and Enter activation.</summary>
    [TestMethod]
    public void ArrowsAndEnter_NavigateGridAndActivateOnlyKeyboardFocus()
    {
        using var h = new UiTestHarness();
        var clicked = string.Empty;
        UiSyntax.Node(h.Ui, out var scope)
            .SizeRelativeV((1, 1))
            .IsFocusScopeV(true);
        UiSyntax.Node(scope, out var top)
            .SizeRelativeV((0, 0)).SizeV((220, 30)).OffsetV((20, 20)).IsFocusableV(true).OnClickF(() => clicked = "top");
        UiSyntax.Node(scope, out var midL)
            .SizeRelativeV((0, 0)).SizeV((100, 30)).OffsetV((20, 70)).IsFocusableV(true).OnClickF(() => clicked = "midL");
        UiSyntax.Node(scope, out var midR)
            .SizeRelativeV((0, 0)).SizeV((100, 30)).OffsetV((140, 70)).IsFocusableV(true).OnClickF(() => clicked = "midR");
        UiSyntax.Node(scope, out var bot)
            .SizeRelativeV((0, 0)).SizeV((220, 30)).OffsetV((20, 120)).IsFocusableV(true).OnClickF(() => clicked = "bot");
        h.Frame();

        PressKey(h, Keys.Down);
        Assert.IsTrue(h.Focus.IsKeyboardFocused(top));

        PressKey(h, Keys.Down);
        Assert.IsTrue(h.Focus.IsKeyboardFocused(midL) || h.Focus.IsKeyboardFocused(midR));

        h.Focus.Focus(midL, true);
        h.Frame();
        PressKey(h, Keys.Right);
        Assert.IsTrue(h.Focus.IsKeyboardFocused(midR));

        PressKey(h, Keys.Right);
        Assert.IsTrue(h.Focus.IsKeyboardFocused(midR));

        PressKey(h, Keys.Down);
        Assert.IsTrue(h.Focus.IsKeyboardFocused(bot));

        PressKey(h, Keys.Down);
        Assert.IsTrue(h.Focus.IsKeyboardFocused(top));

        PressKey(h, Keys.Enter);
        Assert.AreEqual("top", clicked);

        h.Focus.ClearKeyboardNavigation();
        Assert.IsFalse(h.Focus.IsKeyboardNavigation);
        Assert.IsFalse(top.IsFocusedR);
    }

    /// <summary>Suppressing UiMouse clears hover state and ignores clicks while suppressed.</summary>
    [TestMethod]
    public void UiMouse_Suppressed_ClearsHoverAndIgnoresClicks()
    {
        using var h = new UiTestHarness();
        var clicks = 0;
        UiSyntax.Node(h.Ui, out var btn)
            .SizeRelativeV((0, 0))
            .SizeV((100, 40))
            .OffsetV((10, 10))
            .IsSelectableV(true)
            .OnClickF(() => clicks++);
        h.MoveMouse((30, 25));
        h.Frame();
        Assert.IsTrue(btn.IsHoveredR);

        h.UiMouse.IsSuppressed = true;
        Assert.IsFalse(btn.IsHoveredR);

        h.Host.RaiseMouseDown(MouseButton.Left);
        h.Frame();
        h.Host.RaiseMouseUp(MouseButton.Left);
        h.Frame();
        Assert.AreEqual(0, clicks);
        Assert.IsFalse(btn.IsHoveredR);
    }

    /// <summary>Opening a new focus scope while keyboard mode is active automatically focuses its first control.</summary>
    [TestMethod]
    public void FocusScope_OpeningInKeyboardMode_GainsInitialFocusAutomatically()
    {
        using var h = new UiTestHarness();
        var menuOpen = false;
        UiSyntax.Node(h.Ui, out var modal)
            .SizeRelativeV((1, 1))
            .IsFocusScopeV(true)
            .IsDisabledF(() => !menuOpen);
        UiSyntax.Node(modal, out var first)
            .SizeRelativeV((0, 0)).SizeV((120, 30)).OffsetV((20, 20)).IsFocusableV(true);
        UiSyntax.Node(modal, out var second)
            .SizeRelativeV((0, 0)).SizeV((120, 30)).OffsetV((20, 60)).IsFocusableV(true);
        h.Frame();

        // Enter keyboard mode while no scope is open (like gameplay), then open menu -> first gains focus immediately.
        h.Focus.SetKeyboardMode(true);
        h.Frame();
        Assert.IsTrue(h.Focus.IsKeyboardNavigation);

        menuOpen = true;
        h.Frame();
        Assert.IsTrue(h.Focus.IsKeyboardFocused(first));
        Assert.IsFalse(second.IsFocusedR);

        // Explicitly clearing focus within the same open scope does not auto-re-focus.
        h.Focus.Focus(default, false);
        h.Frame();
        Assert.IsFalse(first.IsFocusedR);

        // Opening in pointer mode focuses nothing.
        menuOpen = false;
        h.Focus.ClearKeyboardNavigation();
        h.Frame();
        menuOpen = true;
        h.Frame();
        Assert.IsFalse(first.IsFocusedR);
    }

    /// <summary>Gamepad D-Pad, Left Stick, and A button navigate and activate focus scopes automatically.</summary>
    [TestMethod]
    public void Gamepad_NavigatesAndActivatesFocusScope()
    {
        using var h = new UiTestHarness();
        var clicked = string.Empty;
        UiSyntax.Node(h.Ui, out var scope)
            .SizeRelativeV((1, 1))
            .IsFocusScopeV(true);
        UiSyntax.Node(scope, out var top)
            .SizeRelativeV((0, 0)).SizeV((120, 30)).OffsetV((20, 20)).IsFocusableV(true).OnClickF(() => clicked = "top");
        UiSyntax.Node(scope, out var bottom)
            .SizeRelativeV((0, 0)).SizeV((120, 30)).OffsetV((20, 70)).IsFocusableV(true).OnClickF(() => clicked = "bottom");
        h.Host.Gamepads[0] = new GamepadState();
        h.Frame();
        Assert.IsTrue(h.Runtime.Input.Context.IsActive);

        // D-Pad down focuses first, then second.
        h.Host.Gamepads[0] = new GamepadState { Buttons = GamepadButtons.DPadDown };
        h.Frame();
        h.Host.Gamepads[0] = new GamepadState();
        h.Frame();
        Assert.IsTrue(h.Focus.IsKeyboardFocused(top));

        h.Host.Gamepads[0] = new GamepadState { LeftStick = (0f, 0.9f) };
        h.Frame();
        h.Host.Gamepads[0] = new GamepadState();
        h.Frame();
        Assert.IsTrue(h.Focus.IsKeyboardFocused(bottom));

        // Gamepad A activates focused node.
        h.Host.Gamepads[0] = new GamepadState { Buttons = GamepadButtons.A };
        h.Frame();
        h.Host.Gamepads[0] = new GamepadState();
        h.Frame();
        Assert.AreEqual("bottom", clicked);

        // Disabling focus scope releases the Ui context so gameplay receives Pad.A and LeftStick cleanly.
        scope.Mutate().IsDisabledV(true);
        h.Frame();
        Assert.IsFalse(h.Runtime.Input.Context.IsActive);
    }

    /// <summary>Focusable widgets without OnClick or OnPress leave Confirm unconsumed for custom update handlers.</summary>
    [TestMethod]
    public void FocusScope_CustomConfirmWidget_ReceivesUnconsumedConfirm()
    {
        using var h = new UiTestHarness();
        var activated = 0;
        UiSyntax.Node(h.Ui, out var scope)
            .SizeRelativeV((1, 1))
            .IsFocusScopeV(true);
        UiSyntax.Node(scope, out var item)
            .SizeRelativeV((0, 0)).SizeV((120, 30)).OffsetV((20, 20)).IsFocusableV(true)
            .OnUpdateF(() =>
            {
                if (item.IsFocusedR && h.Runtime.Input.Confirm.WasPressed)
                    activated++;
            });
        h.Frame();

        PressKey(h, Keys.Down);
        Assert.IsTrue(h.Focus.IsKeyboardFocused(item));

        PressKey(h, Keys.Enter);
        Assert.AreEqual(1, activated);
    }

    private static void PressKey(UiTestHarness h, Keys key)
    {
        h.Host.RaiseKeyDown(key);
        h.Frame();
        h.Host.RaiseKeyUp(key);
        h.Frame();
    }
}
