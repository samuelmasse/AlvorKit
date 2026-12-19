namespace AlvorKit;

[TestClass]
public class CursorCaptureTest
{
    /// <summary>Verifies Alt-Tab focus loss releases capture and regaining focus defers capture until an absorbed client click.</summary>
    [TestMethod]
    public void FocusLossAndRegain_DefersCaptureUntilClientClickAndAbsorbsClick()
    {
        var (host, loop) = WindowingTestFactory.Create(new(800, 600));
        host.IsFocused = true;
        var input = new WindowInput(loop);
        var mouse = new Mouse(loop);
        input.CursorMode = CursorMode.Disabled;
        input.Track = true;

        Assert.AreEqual(CursorMode.Disabled, host.CursorMode);
        Assert.IsTrue(mouse.IsCursorCaptured);

        host.RaiseFocusChanged(false);

        Assert.AreEqual(CursorMode.Normal, host.CursorMode);
        Assert.AreEqual(CursorMode.Disabled, input.CursorMode);
        Assert.AreEqual(CursorMode.Disabled, mouse.CursorMode);
        Assert.IsFalse(mouse.IsCursorCaptured);

        host.RaiseFocusChanged(true);

        Assert.AreEqual(CursorMode.Normal, host.CursorMode);
        Assert.IsFalse(mouse.IsCursorCaptured);

        // Redundant per-frame capture requests must not override deferred recapture.
        input.CursorMode = CursorMode.Disabled;
        Assert.AreEqual(CursorMode.Normal, host.CursorMode);
        Assert.IsFalse(mouse.IsCursorCaptured);

        // Moving or scrolling over the unlocked window produces no camera delta or wheel events.
        host.RaiseMouseMove(new(100, 100));
        host.RaiseMouseWheel(new(0, 3));
        host.RaiseUpdate();
        host.RaiseMouseMove(new(250, 150));
        host.RaiseUpdate();

        Assert.AreEqual(Vec2.Zero, mouse.Delta);
        Assert.AreEqual(Vec2.Zero, mouse.Wheel);

        // First client click re-engages capture and is absorbed so it does not trigger gameplay actions.
        host.RaiseMouseDown(MouseButton.Left);

        Assert.AreEqual(CursorMode.Disabled, host.CursorMode);
        Assert.IsTrue(mouse.IsCursorCaptured);
        Assert.IsFalse(mouse.IsMainPressed());
        Assert.IsFalse(mouse.IsMainDown());

        host.RaiseUpdate();
        host.RaiseMouseUp(MouseButton.Left);

        Assert.IsFalse(mouse.IsMainReleased());

        // Subsequent clicks pass through normally.
        host.RaiseUpdate();
        host.RaiseMouseDown(MouseButton.Left);

        Assert.IsTrue(mouse.IsMainPressed());
        Assert.IsTrue(mouse.IsMainDown());
    }

    /// <summary>Verifies system, window-management, and menu keys leave capture free while gameplay keys re-engage capture.</summary>
    [TestMethod]
    public void FocusRegain_SystemKeysStayFreeAndGameplayKeyRecapturesWithoutSwallowing()
    {
        var (host, loop) = WindowingTestFactory.Create(new(800, 600));
        host.IsFocused = true;
        var input = new WindowInput(loop);
        var mouse = new Mouse(loop);
        var keyboard = new Keyboard(loop);
        input.CursorMode = CursorMode.Disabled;
        input.Track = true;

        host.RaiseFocusChanged(false);
        host.RaiseFocusChanged(true);

        Keys[] nonRecaptureKeys =
        [
            Keys.Escape, Keys.Tab, Keys.GraveAccent, Keys.F11, Keys.F12,
            Keys.LeftAlt, Keys.LeftSuper, Keys.LeftShift, Keys.PrintScreen, Keys.Pause
        ];

        foreach (var key in nonRecaptureKeys)
        {
            host.RaiseKeyDown(key);
            host.RaiseKeyUp(key);
            host.RaiseUpdate();
            Assert.AreEqual(CursorMode.Normal, host.CursorMode, $"Key {key} must not recapture.");
            Assert.IsFalse(mouse.IsCursorCaptured, $"Key {key} must not recapture.");
        }

        // Modifier shortcuts like Alt+Space or Win+Left must not recapture.
        host.RaiseKeyDown(Keys.LeftSuper);
        host.RaiseKeyDown(Keys.Left);
        host.RaiseKeyUp(Keys.Left);
        host.RaiseKeyUp(Keys.LeftSuper);
        host.RaiseUpdate();
        Assert.IsFalse(mouse.IsCursorCaptured);

        // Plain gameplay key press immediately re-engages capture and still reaches the game.
        host.RaiseKeyDown(Keys.W);

        Assert.AreEqual(CursorMode.Disabled, host.CursorMode);
        Assert.IsTrue(mouse.IsCursorCaptured);
        Assert.IsTrue(keyboard.IsKeyPressed(Keys.W));
        Assert.IsTrue(keyboard.IsKeyDown(Keys.W));
    }

    /// <summary>Verifies requesting capture while unfocused stays deferred until focused client input.</summary>
    [TestMethod]
    public void UnfocusedCaptureRequest_DefersUntilFocusedInput()
    {
        var (host, loop) = WindowingTestFactory.Create(new(800, 600));
        var input = new WindowInput(loop);
        var mouse = new Mouse(loop);
        input.CursorMode = CursorMode.Captured;

        Assert.AreEqual(CursorMode.Normal, host.CursorMode);
        Assert.AreEqual(CursorMode.Captured, mouse.CursorMode);
        Assert.IsFalse(mouse.IsCursorCaptured);

        host.RaiseFocusChanged(true);

        Assert.AreEqual(CursorMode.Normal, host.CursorMode);
        Assert.IsFalse(mouse.IsCursorCaptured);

        host.RaiseMouseDown(MouseButton.Left);

        Assert.AreEqual(CursorMode.Captured, host.CursorMode);
        Assert.IsTrue(mouse.IsCursorCaptured);
        Assert.IsFalse(mouse.IsMainPressed());
    }

    /// <summary>Verifies menu exit (Normal -> Disabled) while focused engages immediately and Normal mode never absorbs clicks.</summary>
    [TestMethod]
    public void MenuTransitionWhileFocused_CapturesImmediately_AndNormalModeNeverAbsorbsClicks()
    {
        var (host, loop) = WindowingTestFactory.Create(new(800, 600));
        host.IsFocused = true;
        var input = new WindowInput(loop);
        var mouse = new Mouse(loop);
        input.CursorMode = CursorMode.Disabled;

        host.RaiseFocusChanged(false);
        host.RaiseFocusChanged(true);
        Assert.IsFalse(mouse.IsCursorCaptured);

        // Opening menu clears capture; clicking works immediately in Normal mode.
        input.CursorMode = CursorMode.Normal;
        host.RaiseMouseDown(MouseButton.Left);
        Assert.IsTrue(mouse.IsMainPressed());
        host.RaiseMouseUp(MouseButton.Left);
        host.RaiseUpdate();

        // Closing menu back into Disabled while focused engages immediately.
        input.CursorMode = CursorMode.Disabled;
        Assert.AreEqual(CursorMode.Disabled, host.CursorMode);
        Assert.IsTrue(mouse.IsCursorCaptured);
    }

    /// <summary>Verifies GlfwWindowHost wired through WindowLoop never re-grabs GLFW cursor on focus regain until client click.</summary>
    [TestMethod]
    public void GlfwWindowLoop_FocusLossAndRegain_DoesNotRegrabGlfwCursorUntilClick()
    {
        var glfw = new WindowingTestGlfw(new(800, 600), initialIsVisible: true)
        {
            IsFocused = true,
            IsRawMouseMotionSupported = true
        };
        using var host = new GlfwWindowHost(glfw, glfw.Window);
        var loop = new WindowLoop(host);
        var input = new WindowInput(loop);
        var mouse = new Mouse(loop);

        input.CursorMode = CursorMode.Disabled;
        input.Track = true;

        Assert.AreEqual(GlfwCursorMode.Disabled, glfw.LastCursorMode);
        Assert.IsTrue(glfw.LastRawMouseMotion);
        Assert.IsTrue(mouse.IsCursorCaptured);

        glfw.RaiseFocus(false);

        Assert.AreEqual(GlfwCursorMode.Normal, glfw.LastCursorMode);
        Assert.IsFalse(glfw.LastRawMouseMotion);
        Assert.IsFalse(mouse.IsCursorCaptured);

        glfw.InputModeCalls.Clear();
        glfw.RaiseFocus(true);

        // Regaining focus (Alt-Tab or title-bar/resize-border click) must not touch GLFW cursor mode.
        Assert.AreEqual(0, glfw.InputModeCalls.Count);
        Assert.AreEqual(GlfwCursorMode.Normal, glfw.LastCursorMode);
        Assert.IsFalse(glfw.LastRawMouseMotion);
        Assert.IsFalse(mouse.IsCursorCaptured);

        // Clicking inside client area re-enables Disabled + RawMouseMotion and absorbs the click.
        glfw.RaiseMouseButton(GlfwMouseButton.Left, GlfwInputAction.Press);

        Assert.AreEqual(GlfwCursorMode.Disabled, glfw.LastCursorMode);
        Assert.IsTrue(glfw.LastRawMouseMotion);
        Assert.IsTrue(mouse.IsCursorCaptured);
        Assert.IsFalse(mouse.IsMainPressed());
    }
}
