namespace AlvorKit;

[TestClass]
public class AgentGlfwWindowHostAgentTest
{
    /// <summary>Verifies that agent updates run with exactly supplied deltas and accumulated total time.</summary>
    [TestMethod]
    public void AgentGlfwWindowHost_Update_UsesExactDeltasAndTotalTime()
    {
        var host = CreateAgent();
        var loop = new WindowLoop(host);
        var deltas = new double[2];
        var times = new double[2];
        var count = 0;
        loop.Update += (delta) =>
        {
            deltas[count] = delta;
            times[count] = host.Time;
            count++;
        };

        host.Agent.Update(0.02);
        host.Agent.Update(0.03);

        Assert.AreEqual(2, count);
        Assert.AreEqual(0.02, deltas[0]);
        Assert.AreEqual(0.03, deltas[1]);
        Assert.AreEqual(0.02, times[0]);
        Assert.AreEqual(0.05, times[1], 0.0000001);
        Assert.AreEqual(2, host.UpdateCount);
        Assert.AreEqual(0.05, host.Time, 0.0000001);
    }

    /// <summary>Verifies that renders are explicitly requested and buffer swaps are counted.</summary>
    [TestMethod]
    public void AgentGlfwWindowHost_Render_OnlyRunsWhenRequested()
    {
        var host = CreateAgent();
        var loop = new WindowLoop(host);
        var updates = 0;
        var renders = 0;
        loop.Update += (_) => updates++;
        loop.Render += () => renders++;

        host.Agent.Advance(3, 0.01);
        host.Agent.Render();

        Assert.AreEqual(3, updates);
        Assert.AreEqual(1, renders);
        Assert.AreEqual(1, host.RenderCount);
        Assert.AreEqual(1, host.SwapBuffersCount);
    }

    /// <summary>Verifies that per-update mouse panning produces deterministic position and delta state.</summary>
    [TestMethod]
    public void AgentGlfwWindowHost_UpdateWithMouseDelta_PansPerUpdate()
    {
        var host = CreateAgent(new(100, 100), "mouse test", false, VSyncMode.On);
        var loop = new WindowLoop(host);
        var mouse = new Mouse(loop);
        var input = new WindowInput(loop);

        host.Agent.Update(0);
        input.Track = true;
        host.Agent.Advance(2, 0.016, new(2, 3));

        Assert.AreEqual(new Vec2(4, 6), mouse.Position);
        Assert.AreEqual(new Vec2(2, 3), mouse.Delta);
    }

    /// <summary>Verifies that press transitions advance per update even when no render is requested.</summary>
    [TestMethod]
    public void AgentGlfwWindowHost_KeyPress_LastOneUpdateWithoutRendering()
    {
        var host = CreateAgent();
        var loop = new WindowLoop(host);
        var keyboard = new Keyboard(loop);
        var pressedDuringFirstUpdate = false;
        var pressedDuringSecondUpdate = true;
        loop.Update += (_) =>
        {
            pressedDuringFirstUpdate |= host.UpdateCount == 1 && keyboard.IsKeyPressed(Keys.Space);
            pressedDuringSecondUpdate &= host.UpdateCount != 2 || keyboard.IsKeyPressed(Keys.Space);
        };

        host.Agent.PressKey(Keys.Space);
        host.Agent.Update(0.016);
        host.Agent.Update(0.016);

        Assert.IsTrue(pressedDuringFirstUpdate);
        Assert.IsFalse(pressedDuringSecondUpdate);
        Assert.IsTrue(keyboard.IsKeyDown(Keys.Space));
    }

    /// <summary>Verifies that closing the agent host is idempotent and stops future frames.</summary>
    [TestMethod]
    public void AgentGlfwWindowHost_Close_StopsFutureFrames()
    {
        var host = CreateAgent();
        var loop = new WindowLoop(host);
        var unloads = 0;
        var updates = 0;
        loop.Unload += () => unloads++;
        loop.Update += (_) => updates++;

        host.Close();
        host.Close();
        host.Agent.Update(1);
        host.Agent.Render();

        Assert.AreEqual(1, unloads);
        Assert.AreEqual(0, updates);
        Assert.AreEqual(0, host.UpdateCount);
        Assert.AreEqual(0, host.RenderCount);
    }

    /// <summary>Verifies that agent host properties are observable and use fixed agent defaults.</summary>
    [TestMethod]
    public void AgentGlfwWindowHost_Properties_Work()
    {
        var host = CreateAgent(new(3, 4), "agent", false, VSyncMode.Off, 2f);

        host.IsVisible = true;
        host.ClientSize = new(5, 7);
        host.MousePosition = new(5, 6);
        host.WindowState = WindowState.Fullscreen;
        host.CursorMode = CursorMode.Disabled;
        host.CursorShape = CursorShape.Crosshair;
        host.VSyncMode = VSyncMode.On;
        host.Title = "renamed";
        Assert.IsTrue(host.IsVisible);
        Assert.IsTrue(host.IsFocused);
        Assert.IsTrue(host.IsFullscreen);
        Assert.AreEqual(new Vec2u(5u, 7u), host.ClientSize);
        Assert.AreEqual(new Vec2u(1920u, 1080u), host.MonitorSize);
        Assert.AreEqual(2, host.MonitorScale);
        Assert.AreEqual(new Vec2(5, 6), host.MousePosition);
        Assert.AreEqual(CursorMode.Disabled, host.CursorMode);
        Assert.AreEqual(CursorShape.Crosshair, host.CursorShape);
        Assert.AreEqual(VSyncMode.On, host.VSyncMode);
        Assert.AreEqual("renamed", host.Title);
    }

    /// <summary>Verifies that all agent input helpers raise the expected host events.</summary>
    [TestMethod]
    public void AgentGlfwWindowHost_InputHelpers_RaiseEvents()
    {
        var host = CreateAgent();
        var keyRepeats = 0;
        var keyUps = 0;
        var mouseDowns = 0;
        var mouseUps = 0;
        var textInputs = 0;
        var resized = Vec2u.Zero;
        var moved = Vec2i.Zero;
        var wheel = Vec2.Zero;
        host.KeyDown += (e) => keyRepeats += e.IsRepeat ? 1 : 0;
        host.KeyUp += (_) => keyUps++;
        host.MouseDown += (_) => mouseDowns++;
        host.MouseUp += (_) => mouseUps++;
        host.MouseWheel += (e) => wheel = e.Offset;
        host.TextInput += (_) => textInputs++;
        host.Resize += (e) => resized = e.Size;
        host.Move += (e) => moved = e.Position;

        host.Agent.RepeatKey(Keys.A);
        host.Agent.ReleaseKey(Keys.A);
        host.Agent.PressMouse(MouseButton.Left);
        host.Agent.ReleaseMouse(MouseButton.Left);
        host.Agent.ScrollMouse(new(1, -1));
        host.Agent.EnterText(new Rune('x'));
        host.Agent.EnterText("yz");
        host.Agent.SetFocus(false);
        host.Agent.ResizeWindow(new(7, 8));
        host.Agent.MoveWindow(new(9, 10));

        Assert.AreEqual(1, keyRepeats);
        Assert.AreEqual(1, keyUps);
        Assert.AreEqual(1, mouseDowns);
        Assert.AreEqual(1, mouseUps);
        Assert.AreEqual(new Vec2(1, -1), wheel);
        Assert.AreEqual(3, textInputs);
        Assert.IsFalse(host.IsFocused);
        Assert.AreEqual(new Vec2u(7u, 8u), resized);
        Assert.AreEqual(new Vec2i(9, 10), moved);
    }

    /// <summary>Verifies that tracked input state validates values while ignoring unknown keyboard keys.</summary>
    [TestMethod]
    public void AgentGlfwWindowHost_InputState_ValidatesValues()
    {
        var host = CreateAgent();

        host.Agent.PressKey(Keys.Unknown);
        host.Agent.ReleaseKey(Keys.Unknown);

        Assert.IsFalse(host.Agent.Input.HeldKeys.Any());
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => host.Agent.PressKey((Keys)int.MaxValue));
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => host.Agent.PressMouse((MouseButton)int.MaxValue));
    }

    /// <summary>Verifies validation and generated GLFW noop lookup paths.</summary>
    [TestMethod]
    public void AgentGlfwWindowHost_InvalidControlInputs_Throw()
    {
        var host = CreateAgent();

        Assert.ThrowsException<ArgumentOutOfRangeException>(() => host.Agent.Update(-1));
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => host.Agent.Render(double.NaN));
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => host.Agent.Advance(-1, 0));
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => host.ClientSize = (0u, 1u));
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => host.Agent.ResizeWindow((1u, 0u)));
    }

    /// <summary>Verifies the convenience step method runs exactly one update and render.</summary>
    [TestMethod]
    public void AgentGlfwWindowHost_Step_RunsOneUpdateAndRender()
    {
        var host = CreateAgent();
        var loop = new WindowLoop(host);
        var updates = 0;
        var renders = 0;
        loop.Update += (_) => updates++;
        loop.Render += () => renders++;

        host.Agent.Step(0.125);

        Assert.AreEqual(1, updates);
        Assert.AreEqual(1, renders);
        Assert.AreEqual(0.125, host.Time);
    }

    /// <summary>Verifies agent mode avoids native callbacks, cursor changes, gamepad polling, icons, and dispose cursor resets.</summary>
    [TestMethod]
    public void AgentGlfwWindowHost_AgentMode_DoesNotTouchNativeWindowOrCursor()
    {
        var previous = Environment.GetEnvironmentVariable(AgentGlfwWindowHost.AgentEnvironmentVariable);
        try
        {
            Environment.SetEnvironmentVariable(AgentGlfwWindowHost.AgentEnvironmentVariable, "1");
            var glfw = new WindowingTestGlfw(new(800, 600)) { IsRawMouseMotionSupported = true };
            glfw.GamepadStates[0] = default;

            var capture = new DelegateFramebufferCapture(static s => new byte[(int)s.X * (int)s.Y * 4]);

            using (var host = new AgentGlfwWindowHost(glfw, glfw.Window, capture))
            {
                host.IsVisible = true;
                host.CursorMode = CursorMode.Disabled;
                host.CursorShape = CursorShape.Crosshair;
                host.MousePosition = new(42, 84);
                host.WindowState = WindowState.Maximized;
                host.Clipboard = "agent-clip";
                host.Title = "agent-title";
                host.SetIcon((1, 1), [(1, 2, 3, 4)]);
                Assert.IsFalse(host.TryGetGamepad(0, out _));
                host.Close();
            }

            Assert.AreEqual(0, glfw.CallbackRegistrationCount);
            Assert.AreEqual(0, glfw.InputModeCalls.Count);
            Assert.AreEqual(0, glfw.SetCursorPosCalls);
            Assert.AreEqual(0, glfw.CreatedCursorShapes.Count);
            Assert.AreEqual(0, glfw.SetCursors.Count);
            Assert.AreEqual(0, glfw.SetClipboardStringCalls);
            Assert.AreEqual(0, glfw.SetWindowTitleCalls);
            Assert.AreEqual(0, glfw.ShowWindowCalls);
            Assert.AreEqual(0, glfw.HideWindowCalls);
            Assert.AreEqual(0, glfw.MaximizeWindowCalls);
            Assert.AreEqual(0, glfw.SetWindowShouldCloseCalls);
            Assert.AreEqual(0, glfw.SetWindowIconCalls);
            Assert.AreEqual(0, glfw.GetGamepadStateCalls);
        }
        finally
        {
            Environment.SetEnvironmentVariable(AgentGlfwWindowHost.AgentEnvironmentVariable, previous);
        }
    }

    private AgentGlfwWindowHost CreateAgent(
        Vec2u? clientSize = null,
        string title = "AlvorKit.Windowing",
        bool isVisible = false,
        VSyncMode vsyncMode = VSyncMode.On,
        float monitorScale = 1f)
    {
        var size = clientSize ?? new(800, 600);
        var glfw = new WindowingTestGlfw(size, isVisible);
        IFramebufferCapture capture = new DelegateFramebufferCapture(s => new byte[(int)s.X * (int)s.Y * 4]);
        return new(glfw, glfw.Window, capture, size, title, isVisible, vsyncMode, monitorScale);
    }
}
