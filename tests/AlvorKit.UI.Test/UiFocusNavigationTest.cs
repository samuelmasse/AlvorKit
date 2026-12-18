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

    /// <summary>Vertical navigation stays inside scrollable containers until their edge, and right stick scrolls smoothly.</summary>
    [TestMethod]
    public void ScrollContainer_StaysInsideUntilEdge_AndRightStickScrolls()
    {
        using var h = new UiTestHarness();
        var scrollOffset = 0f;
        var rows = new EntMut[6];

        UiSyntax.Node(h.Ui, out var scope)
            .SizeRelativeV((1, 1))
            .IsFocusScopeV(true);

        UiSyntax.Node(scope, out var viewport)
            .SizeRelativeV((0, 0)).SizeV((300, 120)).OffsetV((40, 40))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSizingV(InnerSizing.None)
            .InnerScrollOffsetF(() => (0f, -scrollOffset))
            .IsScrollableV(true)
            .OnScrollF(delta => scrollOffset = Math.Clamp(scrollOffset - (delta.Y * 40f), 0f, 300f));
        {
            UiSyntax.Node(viewport, out var content)
                .SizeRelativeV((1, 0)).SizeV((0, 340));
            {
                for (var i = 0; i < rows.Length; i++)
                {
                    // Add an extra 40px header gap before row 3 so row 3 sits below the footer in screen Y before scrolling.
                    var y = (i * 44f) + (i >= 3 ? 40f : 0f);
                    var rowTop = y;
                    var rowBottom = y + 36f;
                    UiSyntax.Node(content, out rows[i])
                        .SizeRelativeV((0, 0)).SizeV((260, 36)).OffsetV((10, y)).IsFocusableV(true)
                        .OnFocusF(() =>
                        {
                            if (rowTop < scrollOffset)
                                scrollOffset = Math.Clamp(rowTop, 0f, 300f);
                            else if (rowBottom > scrollOffset + 120f)
                                scrollOffset = Math.Clamp(rowBottom - 120f, 0f, 300f);
                        });
                }
            }
        }

        UiSyntax.Node(scope, out var footer)
            .SizeRelativeV((0, 0)).SizeV((140, 36)).OffsetV((120, 175)).IsFocusableV(true);

        h.Frame();
        h.Focus.Focus(rows[0], true);
        h.Frame();

        // Pressing Down walks every row inside the scroll container without jumping prematurely to footer.
        for (var i = 1; i < rows.Length; i++)
        {
            PressKey(h, Keys.Down);
            Assert.IsTrue(h.Focus.IsKeyboardFocused(rows[i]), $"Expected focus on row {i}, got {h.Focus.Focused}");
        }

        // Pressing Down on the last row now cleanly exits to the footer below.
        PressKey(h, Keys.Down);
        Assert.IsTrue(h.Focus.IsKeyboardFocused(footer));

        // Reset scroll to top -> pressing Down on footer wraps cleanly to visible top row 0.
        scrollOffset = 0f;
        h.Frame();
        PressKey(h, Keys.Down);
        Assert.IsTrue(h.Focus.IsKeyboardFocused(rows[0]));

        // Right stick down increases scrollOffset at the boosted speed (16.5 steps/s); right stick up decreases it.
        h.Host.Gamepads[0] = new GamepadState { RightStick = (0f, 1f) };
        h.Frame();
        h.Frame();
        var scrolledDown = scrollOffset;
        Assert.IsTrue(scrolledDown > 18f, $"Expected boosted right-stick scroll > 18px over 2 frames, got {scrolledDown}");

        h.Host.Gamepads[0] = new GamepadState { RightStick = (0f, -1f) };
        h.Frame();
        Assert.IsTrue(scrollOffset < scrolledDown);
    }

    /// <summary>Scrolling past the focused control causes directional input to pick up from the first visible control.</summary>
    [TestMethod]
    public void ScrollContainer_ScrolledPastFocus_PicksUpFromFirstVisibleControl()
    {
        using var h = new UiTestHarness();
        var scrollOffset = 0f;
        var leftCols = new EntMut[8];
        var rightCols = new EntMut[8];

        UiSyntax.Node(h.Ui, out var scope)
            .SizeRelativeV((1, 1))
            .IsFocusScopeV(true);

        // Viewport is 132px tall (fits 3 rows of 36px + 8px gap = 44px pitch).
        UiSyntax.Node(scope, out var viewport)
            .SizeRelativeV((0, 0)).SizeV((320, 132)).OffsetV((40, 40))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSizingV(InnerSizing.None)
            .InnerScrollOffsetF(() => (0f, -scrollOffset))
            .IsScrollableV(true)
            .OnScrollF(delta => scrollOffset = Math.Clamp(scrollOffset - (delta.Y * 40f), 0f, 400f));
        {
            UiSyntax.Node(viewport, out var content)
                .SizeRelativeV((1, 0)).SizeV((0, 400));
            {
                for (var i = 0; i < leftCols.Length; i++)
                {
                    var y = i * 44f;
                    UiSyntax.Node(content, out leftCols[i])
                        .SizeRelativeV((0, 0)).SizeV((120, 36)).OffsetV((10, y)).IsFocusableV(true);
                    UiSyntax.Node(content, out rightCols[i])
                        .SizeRelativeV((0, 0)).SizeV((120, 36)).OffsetV((160, y)).IsFocusableV(true);
                }
            }
        }

        h.Frame();

        // Focus row 0 right column, then scroll down to 120px:
        // row 2 is at y = 88..124 -> only 4px visible at top edge (skipped), rows 3..5 are fully visible.
        h.Focus.Focus(rightCols[0], true);
        scrollOffset = 120f;
        h.Frame();

        // Down picks topmost visible row (row 3) and preserves column alignment (rightCols[3]).
        PressKey(h, Keys.Down);
        Assert.IsTrue(h.Focus.IsKeyboardFocused(rightCols[3]), $"Expected rightCols[3], got {h.Focus.Focused}");

        // Focus row 0 again while scrolled down -> Up picks bottommost visible row (row 5).
        h.Focus.Focus(leftCols[0], true);
        h.Frame();
        PressKey(h, Keys.Up);
        Assert.IsTrue(h.Focus.IsKeyboardFocused(leftCols[5]), $"Expected leftCols[5], got {h.Focus.Focused}");

        // Focus row 0 again while scrolled down -> Right picks topmost visible leftmost, Left picks topmost visible rightmost.
        h.Focus.Focus(leftCols[0], true);
        h.Frame();
        PressKey(h, Keys.Right);
        Assert.IsTrue(h.Focus.IsKeyboardFocused(leftCols[3]), $"Expected leftCols[3], got {h.Focus.Focused}");

        h.Focus.Focus(leftCols[0], true);
        h.Frame();
        PressKey(h, Keys.Left);
        Assert.IsTrue(h.Focus.IsKeyboardFocused(rightCols[3]), $"Expected rightCols[3], got {h.Focus.Focused}");

        // Focus row 7 (bottom), then scroll back to top (rows 0..2 visible):
        // Up picks bottommost visible (row 2), Down picks topmost visible (row 0).
        h.Focus.Focus(leftCols[7], true);
        scrollOffset = 0f;
        h.Frame();
        PressKey(h, Keys.Up);
        Assert.IsTrue(h.Focus.IsKeyboardFocused(leftCols[2]), $"Expected leftCols[2], got {h.Focus.Focused}");

        h.Focus.Focus(leftCols[7], true);
        h.Frame();
        PressKey(h, Keys.Down);
        Assert.IsTrue(h.Focus.IsKeyboardFocused(leftCols[0]), $"Expected leftCols[0], got {h.Focus.Focused}");
    }

    private static void PressKey(UiTestHarness h, Keys key)
    {
        h.Host.RaiseKeyDown(key);
        h.Frame();
        h.Host.RaiseKeyUp(key);
        h.Frame();
    }
}
