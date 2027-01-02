namespace AlvorKit;

/// <summary>GLFW window host that switches inherited window behavior to deterministic agent control when requested.</summary>
[ExcludeFromCodeCoverage(
    Justification = "Bridges deterministic agent state to native GLFW behavior; extracted state and driver logic are covered directly.")]
public class AgentGlfwWindowHost : GlfwWindowHost, IAgentWindowHost
{
    /// <summary>The environment variable whose presence selects deterministic agent mode.</summary>
    public const string AgentEnvironmentVariable = "ALVORKIT_WINDOWING_AGENT";
    /// <summary>The optional environment variable that overrides the simulated monitor scale in agent mode.</summary>
    public const string AgentMonitorScaleEnvironmentVariable = "ALVORKIT_WINDOWING_AGENT_MONITOR_SCALE";
    /// <summary>The optional environment variable naming the active AlvorSense session.</summary>
    public const string SessionIdEnvironmentVariable = "ALVORSENSE_SESSION_ID";
    /// <summary>The optional environment variable pointing to the session's live-events JSONL log file.</summary>
    public const string EventsLogEnvironmentVariable = "ALVORSENSE_EVENTS_LOG";

    private readonly AgentWindowEventDriver agent;
    private readonly AgentWindowCommandLoop commandLoop;
    private readonly AgentWindowInputGate inputGate = new();
    private readonly AgentWindowLiveEventLog liveEvents = new();
    private readonly AgentWindowState state;
    private readonly bool useAgent;
    private Action? captureBeforeSwap;
    private IAgentUiLocator? uiLocator;

    private bool IsSynthetic => useAgent || inputGate.IsReserved;
    internal bool IsAgentMode => useAgent;
    internal double Time => state.Time;
    internal int UpdateCount => state.UpdateCount;
    internal int RenderCount => state.RenderCount;
    internal int SwapBuffersCount => state.SwapBuffersCount;
    internal int RunCount => state.RunCount;
    internal AgentWindowEventDriver Agent => agent;
    internal bool IsInputReserved => inputGate.IsReserved;
    /// <summary>Gets the optional AlvorSense session id configured for this host.</summary>
    public string? SessionId => liveEvents.SessionId;
    /// <summary>Gets the optional JSONL live-events log path configured for this host.</summary>
    public string? EventsLogPath => liveEvents.LogPath;
    /// <summary>Gets the registered UI locator used by UI-aware agent commands, or <see langword="null" />.</summary>
    public IAgentUiLocator? UiLocator => uiLocator;
    /// <summary>Gets the registered live-event sink receiving structured agent events, or <see langword="null" />.</summary>
    public IAgentLiveEventSink? LiveEventSink => liveEvents.Sink;
    /// <inheritdoc />
    protected override bool AcceptsNativeEvents => !useAgent && inputGate.AcceptsNativeEvents;
    /// <inheritdoc />
    public override bool IsExiting => IsSynthetic ? state.IsExiting : base.IsExiting;
    /// <inheritdoc />
    public override bool IsFocused => IsSynthetic ? state.IsFocused : base.IsFocused;
    /// <inheritdoc />
    public override bool IsFullscreen => IsSynthetic ? state.IsFullscreen : base.IsFullscreen;
    /// <inheritdoc />
    public override Vec2u MonitorSize => useAgent ? state.MonitorSize : base.MonitorSize;
    /// <inheritdoc />
    public override float MonitorScale => useAgent ? state.MonitorScale : base.MonitorScale;
    /// <inheritdoc />
    public override int MonitorIndex
    {
        get => IsSynthetic ? state.MonitorIndex : base.MonitorIndex;
        set { if (IsSynthetic) state.MonitorIndex = Math.Max(0, value); else base.MonitorIndex = value; }
    }

    /// <inheritdoc />
    public override bool IsVisible
    {
        get => IsSynthetic ? state.IsVisible : base.IsVisible;
        set { if (IsSynthetic) state.IsVisible = value; else base.IsVisible = value; }
    }
    /// <inheritdoc />
    public override Vec2 MousePosition
    {
        get => IsSynthetic ? state.MousePosition : base.MousePosition;
        set { if (IsSynthetic) state.MousePosition = value; else base.MousePosition = value; }
    }
    /// <inheritdoc />
    public override WindowState WindowState
    {
        get => IsSynthetic ? state.WindowState : base.WindowState;
        set { if (IsSynthetic) state.WindowState = value; else base.WindowState = value; }
    }
    /// <inheritdoc />
    public override CursorMode CursorMode
    {
        get => IsSynthetic ? state.CursorMode : base.CursorMode;
        set { if (IsSynthetic) state.CursorMode = value; else base.CursorMode = value; }
    }
    /// <inheritdoc />
    public override CursorShape CursorShape
    {
        get => IsSynthetic ? state.CursorShape : base.CursorShape;
        set { if (IsSynthetic) state.CursorShape = value; else base.CursorShape = value; }
    }
    /// <inheritdoc />
    public override VSyncMode VSyncMode
    {
        get => IsSynthetic ? state.VSyncMode : base.VSyncMode;
        set { if (IsSynthetic) state.VSyncMode = value; else base.VSyncMode = value; }
    }
    /// <inheritdoc />
    public override int MaxFps
    {
        get => IsSynthetic ? state.MaxFps : base.MaxFps;
        set { if (IsSynthetic) state.MaxFps = Math.Max(0, value); else base.MaxFps = value; }
    }
    /// <inheritdoc />
    public override int BackgroundMaxFps
    {
        get => IsSynthetic ? state.BackgroundMaxFps : base.BackgroundMaxFps;
        set { if (IsSynthetic) state.BackgroundMaxFps = Math.Max(0, value); else base.BackgroundMaxFps = value; }
    }
    /// <inheritdoc />
    public override string Title
    {
        get => IsSynthetic ? state.Title : base.Title;
        set { if (IsSynthetic) state.Title = value; else base.Title = value; }
    }
    /// <inheritdoc />
    public override string Clipboard
    {
        get => IsSynthetic ? state.Clipboard : base.Clipboard;
        set { if (IsSynthetic) state.Clipboard = value; else base.Clipboard = value; }
    }
    /// <inheritdoc />
    public override Vec2u ClientSize
    {
        get => useAgent ? state.ClientSize : base.ClientSize;
        set { if (IsSynthetic) SetAgentClientSize(value); else base.ClientSize = value; }
    }

    /// <summary>Wraps an existing OpenGL GLFW window and switches to agent mode when requested.</summary>
    public AgentGlfwWindowHost(Glfw glfw, GlfwWindow window, IFramebufferCapture capture)
        : this(glfw, window, new GlfwOpenGLPresenter(glfw, window), capture)
    {
    }

    /// <summary>Wraps an existing GLFW window with a graphics presenter and capture reader.</summary>
    public AgentGlfwWindowHost(
        Glfw glfw,
        GlfwWindow window,
        IGraphicsPresenter presenter,
        IFramebufferCapture capture)
        : this(glfw, window, presenter, capture, null)
    {
    }

    /// <summary>Wraps an existing GLFW window with a graphics presenter, capture reader, and optional offline audio sink host.</summary>
    public AgentGlfwWindowHost(
        Glfw glfw,
        GlfwWindow window,
        IGraphicsPresenter presenter,
        IFramebufferCapture capture,
        IOfflineAudioSinkHost? audioSinkHost) : base(glfw, window, presenter, !IsAgentEnvironmentPresent())
    {
        useAgent = IsAgentEnvironmentPresent();
        state = new(useAgent ? ReadAgentMonitorScale() : 1f);
        state.Initialize(base.ClientSize, base.Title, base.IsVisible, base.VSyncMode);

        if (!useAgent)
        {
            state.MousePosition = base.MousePosition;
            state.IsFocused = base.IsFocused;
        }

        commandLoop = new(this, capture, audioSinkHost);
        agent = CreateEventDriver();

        if (useAgent)
            base.IsVisible = false;
    }

    /// <summary>Creates a deterministic agent host for tests.</summary>
    internal AgentGlfwWindowHost(
        Glfw glfw,
        GlfwWindow window,
        IFramebufferCapture capture,
        Vec2u clientSize,
        string title = "AlvorKit.Windowing",
        bool isVisible = false,
        VSyncMode vsyncMode = VSyncMode.On,
        float monitorScale = 1f,
        TextReader? agentInput = null,
        TextWriter? agentOutput = null,
        Action<IFramebufferCapture, Vec2u, string>? screenshotSave = null,
        IOfflineAudioSinkHost? audioSinkHost = null)
        : base(glfw, window, new GlfwOpenGLPresenter(glfw, window), false)
    {
        useAgent = true;
        state = new(monitorScale);
        state.Initialize(clientSize, title, isVisible, vsyncMode);
        commandLoop = new(this, capture, audioSinkHost, agentInput, agentOutput, screenshotSave);
        agent = CreateEventDriver();
    }

    /// <summary>Registers or clears the UI locator used by UI-aware agent commands.</summary>
    /// <param name="locator">UI locator implementation, or <see langword="null" /> to clear.</param>
    public void SetUiLocator(IAgentUiLocator? locator) => uiLocator = locator;

    /// <summary>Registers or clears the live-event sink that receives structured agent events.</summary>
    /// <param name="sink">Live-event sink implementation, or <see langword="null" /> to clear.</param>
    public void SetLiveEventSink(IAgentLiveEventSink? sink) => liveEvents.SetSink(sink);

    /// <summary>Publishes one structured live event to the session JSONL log and any registered sink.</summary>
    /// <param name="liveEvent">Structured event to record and forward.</param>
    public void PublishLiveEvent(AgentLiveEvent liveEvent) => liveEvents.Publish(liveEvent);

    /// <summary>Moves the synthetic pointer to an absolute client-space position.</summary>
    /// <param name="position">Target client-space pointer position.</param>
    public void MovePointer(Vec2 position)
    {
        using var reservation = ReserveIfLive();
        agent.MoveMouse(position);
    }

    /// <summary>Moves to a client-space position and runs a one-frame left-button click.</summary>
    /// <param name="position">Target client-space click position.</param>
    public void ClickPointer(Vec2 position) => ClickPointer(position, AgentWindowGestureDriver.DefaultDelta);

    /// <summary>Moves to a client-space position and runs a one-frame left-button click using an explicit delta.</summary>
    /// <param name="position">Target client-space click position.</param>
    /// <param name="deltaSeconds">Delta seconds used for press and release update frames.</param>
    public void ClickPointer(Vec2 position, double deltaSeconds)
    {
        using var reservation = ReserveIfLive();
        AgentWindowGestureDriver.Click(agent, position, deltaSeconds);
    }

    /// <summary>Moves to a client-space position and advances two hover frames.</summary>
    /// <param name="position">Target client-space hover position.</param>
    public void HoverPointer(Vec2 position) => HoverPointer(position, AgentWindowGestureDriver.DefaultDelta);

    /// <summary>Moves to a client-space position and advances two hover frames using an explicit delta.</summary>
    /// <param name="position">Target client-space hover position.</param>
    /// <param name="deltaSeconds">Delta seconds used for each hover update frame.</param>
    public void HoverPointer(Vec2 position, double deltaSeconds)
    {
        using var reservation = ReserveIfLive();
        AgentWindowGestureDriver.Hover(agent, position, deltaSeconds);
    }

    /// <summary>Runs a deterministic left-button drag between two client-space positions.</summary>
    /// <param name="start">Drag start position in client coordinates.</param>
    /// <param name="end">Drag end position in client coordinates.</param>
    /// <param name="steps">Number of move updates between start and end.</param>
    /// <param name="deltaSeconds">Delta seconds used for each drag update and the release update.</param>
    public void DragPointer(Vec2 start, Vec2 end, int steps, double deltaSeconds)
    {
        using var reservation = ReserveIfLive();
        AgentWindowGestureDriver.Drag(agent, start, end, steps, deltaSeconds);
    }

    /// <summary>Runs a deterministic one-frame press and release of <paramref name="key"/>.</summary>
    /// <param name="key">Target key to press and release.</param>
    public void PressKey(Keys key) => PressKey(key, AgentWindowGestureDriver.DefaultDelta);

    /// <summary>Runs a deterministic press and release of <paramref name="key"/> using an explicit delta.</summary>
    /// <param name="key">Target key to press and release.</param>
    /// <param name="deltaSeconds">Delta seconds used for press and release update frames.</param>
    public void PressKey(Keys key, double deltaSeconds)
    {
        using var reservation = ReserveIfLive();
        agent.PressKey(key);
        agent.Update(deltaSeconds);
        agent.ReleaseKey(key);
        agent.Update(deltaSeconds);
    }

    /// <summary>Overrides the live-events session id and JSONL path for tests.</summary>
    internal void ConfigureLiveEvents(string? sessionId, string? eventsLogPath) =>
        liveEvents.Configure(sessionId, eventsLogPath);

    /// <inheritdoc />
    public override void GetMonitors(List<MonitorInfo> destination)
    {
        if (!useAgent)
        {
            base.GetMonitors(destination);
            return;
        }

        destination.Clear();
        destination.Add(new("Agent Display", 0, Vec2i.Zero, ((int)state.MonitorSize.X, (int)state.MonitorSize.Y), 60, true));
    }

    /// <inheritdoc />
    public override void Close() { if (IsSynthetic) agent.Close(); else base.Close(); }
    /// <inheritdoc />
    public override void CancelClose() { if (IsSynthetic) state.IsExiting = false; else base.CancelClose(); }

    /// <inheritdoc />
    public override void SwapBuffers()
    {
        if (useAgent)
        {
            var capture = captureBeforeSwap;
            captureBeforeSwap = null;
            capture?.Invoke();
            state.SwapBuffersCount++;
        }

        base.SwapBuffers();
    }

    /// <inheritdoc />
    public override bool TryGetGamepad(int index, out GamepadState gamepadState)
    {
        if (IsSynthetic)
            return state.Input.TryGetGamepad(index, out gamepadState);

        return base.TryGetGamepad(index, out gamepadState);
    }

    /// <inheritdoc />
    public override bool TryGetGamepadInfo(int index, out GamepadInfo info)
    {
        if (IsSynthetic)
            return state.Input.TryGetGamepadInfo(index, out info);

        return base.TryGetGamepadInfo(index, out info);
    }

    /// <inheritdoc />
    public override bool TryGetRawJoystick(
        int index, Span<float> axes, out int axisCount, Span<byte> buttons, out int buttonCount, Span<byte> hats, out int hatCount)
    {
        if (IsSynthetic)
        {
            axisCount = 0;
            buttonCount = 0;
            hatCount = 0;
            return false;
        }

        return base.TryGetRawJoystick(index, axes, out axisCount, buttons, out buttonCount, hats, out hatCount);
    }

    /// <inheritdoc />
    public override bool UpdateGamepadMappings(string mappings) =>
        IsSynthetic ? !string.IsNullOrWhiteSpace(mappings) : base.UpdateGamepadMappings(mappings);

    /// <inheritdoc />
    public override bool TryGetKeyName(Keys key, Span<char> destination, out int written)
    {
        if (!IsSynthetic)
            return base.TryGetKeyName(key, destination, out written);

        var ch = SyntheticKeyChar(key);

        if (ch == '\0' || destination.IsEmpty)
        {
            written = 0;
            return false;
        }

        destination[0] = ch;
        written = 1;
        return true;
    }

    /// <inheritdoc />
    public override void SetIcon(Vec2u size, ReadOnlySpan<Vec4u8> pixels) { if (!IsSynthetic) base.SetIcon(size, pixels); }

    /// <inheritdoc />
    public override void SetIcons(ReadOnlySpan<WindowIconImage> images) { if (!IsSynthetic) base.SetIcons(images); }

    /// <inheritdoc />
    public override void Run()
    {
        if (!useAgent) { base.Run(); return; }

        state.RunCount++;
        commandLoop.Run();
    }

    /// <inheritdoc />
    public override void Dispose()
    {
        commandLoop.Dispose();

        if (!useAgent)
            base.Dispose();
    }

    /// <summary>Renders one agent frame and captures its drawable framebuffer before the host swaps it away.</summary>
    internal void RenderAndCapture(Action capture)
    {
        if (captureBeforeSwap != null)
            throw new InvalidOperationException("The window already has a pending framebuffer capture.");

        captureBeforeSwap = capture;

        try
        {
            agent.Render();

            if (captureBeforeSwap != null)
                throw new InvalidOperationException("The game did not expose a drawable framebuffer for the screenshot command.");
        }
        finally { captureBeforeSwap = null; }
    }

    /// <summary>Begins an exclusive synthetic-input transaction on the window thread without mutating native host state.</summary>
    internal IDisposable ReserveInput()
    {
        var reservation = inputGate.Reserve();

        if (!useAgent)
            SnapshotNativeState();

        return reservation;
    }

    /// <inheritdoc />
    protected override void BeforePollEvents() => inputGate.BeforePoll();
    /// <inheritdoc />
    protected override void AfterPollEvents() => inputGate.AfterPoll();

    private IDisposable? ReserveIfLive() => !useAgent && !inputGate.IsReserved ? ReserveInput() : null;

    private void SnapshotNativeState()
    {
        state.Initialize(base.ClientSize, base.Title, base.IsVisible, base.VSyncMode);
        state.WindowState = base.WindowState;
        state.CursorMode = base.CursorMode;
        state.CursorShape = base.CursorShape;
        state.IsFocused = true;
        state.IsExiting = base.IsExiting;
    }

    private AgentWindowEventDriver CreateEventDriver() =>
        new(
            state, OnClosing, OnUpdateFrame, OnRenderFrame,
            OnKeyDown, OnKeyUp, OnMouseDown, OnMouseUp, OnMouseMove, OnMouseWheel,
            OnTextInput, OnResize, OnMove, SetAgentClientSize, OnFocusChanged, OnGamepadConnectionChanged, OnFilesDropped,
            commandLoop.OnUpdate);

    private static char SyntheticKeyChar(Keys key) => key switch
    {
        >= Keys.A and <= Keys.Z => (char)('a' + ((int)key - (int)Keys.A)),
        >= Keys.D0 and <= Keys.D9 => (char)('0' + ((int)key - (int)Keys.D0)),
        Keys.Apostrophe => '\'',
        Keys.Comma => ',',
        Keys.Minus => '-',
        Keys.Period => '.',
        Keys.Slash => '/',
        Keys.Semicolon => ';',
        Keys.Equal => '=',
        Keys.LeftBracket => '[',
        Keys.Backslash => '\\',
        Keys.RightBracket => ']',
        Keys.GraveAccent => '`',
        _ => '\0'
    };

    private void SetAgentClientSize(Vec2u size)
    {
        state.ClientSize = size;

        if (!useAgent)
            return;

        base.ClientSize = state.ClientSize;
        state.ClientSize = base.ClientSize;
    }

    private static bool IsAgentEnvironmentPresent() => Environment.GetEnvironmentVariable(AgentEnvironmentVariable) != null;

    private static float ReadAgentMonitorScale()
    {
        var value = Environment.GetEnvironmentVariable(AgentMonitorScaleEnvironmentVariable);

        if (string.IsNullOrWhiteSpace(value))
            return 1f;

        return float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var scale)
            ? scale
            : throw new InvalidOperationException($"{AgentMonitorScaleEnvironmentVariable} must be a finite positive number.");
    }
}
