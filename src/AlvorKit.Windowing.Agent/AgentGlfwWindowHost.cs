namespace AlvorKit;

/// <summary>GLFW window host that switches inherited window behavior to deterministic agent control when requested.</summary>
[ExcludeFromCodeCoverage(Justification = "Bridges deterministic agent state to native GLFW behavior; extracted state and driver logic are covered directly.")]
public class AgentGlfwWindowHost : GlfwWindowHost
{
    /// <summary>The environment variable whose presence selects deterministic agent mode.</summary>
    public const string AgentEnvironmentVariable = "ALVORKIT_WINDOWING_AGENT";
    /// <summary>The optional environment variable that overrides the simulated monitor scale in agent mode.</summary>
    public const string AgentMonitorScaleEnvironmentVariable = "ALVORKIT_WINDOWING_AGENT_MONITOR_SCALE";
    /// <summary>Raises deterministic input and frame events for this host.</summary>
    private readonly AgentWindowEventDriver agent;
    /// <summary>Runs scripted agent input and optional screenshot capture for this host.</summary>
    private readonly AgentWindowCommandLoop commandLoop;
    private readonly AgentWindowState state;
    private readonly bool useAgent;

    /// <summary>One-shot framebuffer callback consumed immediately before the next agent buffer swap.</summary>
    private Action? captureBeforeSwap;

    /// <summary>Coordinates exclusive synthetic input and the native poll quarantined after its release.</summary>
    private readonly AgentWindowInputGate inputGate = new();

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
        IFramebufferCapture capture) : base(glfw, window, presenter)
    {
        useAgent = IsAgentEnvironmentPresent();
        state = new(useAgent ? ReadAgentMonitorScale() : 1f);
        state.Initialize(base.ClientSize, base.Title, base.IsVisible, base.IsVSyncEnabled);

        if (!useAgent)
        {
            state.MousePosition = base.MousePosition;
            state.IsFocused = base.IsFocused;
        }

        agent = CreateEventDriver();

        if (useAgent)
            base.IsVisible = false;

        commandLoop = new(this, capture);
    }

    /// <summary>Creates a deterministic agent host for tests.</summary>
    internal AgentGlfwWindowHost(
        Glfw glfw,
        GlfwWindow window,
        IFramebufferCapture capture,
        Vec2u clientSize,
        string title = "AlvorKit.Windowing",
        bool isVisible = false,
        bool isVSyncEnabled = true,
        float monitorScale = 1f,
        TextReader? agentInput = null,
        TextWriter? agentOutput = null,
        Action<IFramebufferCapture, Vec2u, string>? screenshotSave = null) : base(glfw, window)
    {
        useAgent = true;
        state = new(monitorScale);
        state.Initialize(clientSize, title, isVisible, isVSyncEnabled);
        agent = CreateEventDriver();
        commandLoop = new(this, capture, agentInput, agentOutput, screenshotSave);
    }

    /// <summary>Gets whether this host currently runs deterministic agent behavior.</summary>
    internal bool IsAgentMode => useAgent;

    /// <summary>Gets deterministic seconds elapsed since this host entered agent mode.</summary>
    internal double Time => state.Time;

    /// <summary>Gets the number of agent-requested update callbacks issued by this host.</summary>
    internal int UpdateCount => state.UpdateCount;

    /// <summary>Gets the number of agent-requested render callbacks issued by this host.</summary>
    internal int RenderCount => state.RenderCount;

    /// <summary>Gets the number of buffer swaps requested in agent mode.</summary>
    internal int SwapBuffersCount => state.SwapBuffersCount;

    /// <summary>Gets the number of times the agent command loop was started.</summary>
    internal int RunCount => state.RunCount;

    /// <summary>Gets the deterministic event driver used by agent commands.</summary>
    internal AgentWindowEventDriver Agent => agent;

    /// <summary>Gets whether an exclusive puppet transaction currently owns native input delivery.</summary>
    internal bool IsInputReserved => inputGate.IsReserved;

    /// <inheritdoc />
    public override bool IsExiting => useAgent ? state.IsExiting : base.IsExiting;

    /// <inheritdoc />
    public override bool IsFocused => useAgent ? state.IsFocused : base.IsFocused;

    /// <inheritdoc />
    public override bool IsFullscreen => useAgent ? state.IsFullscreen : base.IsFullscreen;

    /// <inheritdoc />
    public override Vec2u MonitorSize => useAgent ? state.MonitorSize : base.MonitorSize;

    /// <inheritdoc />
    public override float MonitorScale => useAgent ? state.MonitorScale : base.MonitorScale;

    /// <inheritdoc />
    public override bool IsVisible { get => useAgent ? state.IsVisible : base.IsVisible; set { if (useAgent) state.IsVisible = value; else base.IsVisible = value; } }

    /// <inheritdoc />
    public override Vec2 MousePosition
    { get => useAgent ? state.MousePosition : base.MousePosition; set { if (useAgent) state.MousePosition = value; else base.MousePosition = value; } }

    /// <inheritdoc />
    public override WindowState WindowState
    { get => useAgent ? state.WindowState : base.WindowState; set { if (useAgent) state.WindowState = value; else base.WindowState = value; } }

    /// <inheritdoc />
    public override CursorMode CursorMode
    { get => useAgent ? state.CursorMode : base.CursorMode; set { if (useAgent) state.CursorMode = value; else base.CursorMode = value; } }

    /// <inheritdoc />
    public override CursorShape CursorShape
    { get => useAgent ? state.CursorShape : base.CursorShape; set { if (useAgent) state.CursorShape = value; else base.CursorShape = value; } }

    /// <inheritdoc />
    public override bool IsVSyncEnabled
    { get => useAgent ? state.IsVSyncEnabled : base.IsVSyncEnabled; set { if (useAgent) state.IsVSyncEnabled = value; else base.IsVSyncEnabled = value; } }

    /// <inheritdoc />
    public override string Title { get => useAgent ? state.Title : base.Title; set { if (useAgent) state.Title = value; else base.Title = value; } }

    /// <inheritdoc />
    public override string Clipboard { get => useAgent ? state.Clipboard : base.Clipboard; set { if (useAgent) state.Clipboard = value; else base.Clipboard = value; } }

    /// <inheritdoc />
    public override Vec2u ClientSize
    { get => useAgent ? state.ClientSize : base.ClientSize; set { if (useAgent) SetAgentClientSize(value); else base.ClientSize = value; } }

    /// <inheritdoc />
    public override void Close() { if (useAgent) agent.Close(); else base.Close(); }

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
    public override void Run() { if (!useAgent) base.Run(); else { state.RunCount++; commandLoop.Run(); } }

    /// <summary>Renders one agent frame and captures its drawable framebuffer before the host swaps it away.</summary>
    internal void RenderAndCapture(Action capture)
    {
        if (captureBeforeSwap is not null)
            throw new InvalidOperationException("The window already has a pending framebuffer capture.");

        captureBeforeSwap = capture;
        try
        {
            agent.Render();
            if (captureBeforeSwap is not null)
                throw new InvalidOperationException("The game did not expose a drawable framebuffer for the screenshot command.");
        }
        finally
        {
            captureBeforeSwap = null;
        }
    }

    /// <summary>Begins an exclusive synthetic-input transaction on the window thread.</summary>
    internal IDisposable ReserveInput() => inputGate.Reserve();

    /// <inheritdoc />
    protected override bool AcceptsNativeEvents => inputGate.AcceptsNativeEvents;

    /// <inheritdoc />
    protected override void BeforePollEvents() => inputGate.BeforePoll();

    /// <inheritdoc />
    protected override void AfterPollEvents() => inputGate.AfterPoll();

    /// <summary>Creates the composed driver that raises protected host events.</summary>
    /// <returns>The configured event driver.</returns>
    private AgentWindowEventDriver CreateEventDriver() =>
        new(
            state,
            OnClosing,
            OnUpdateFrame,
            OnRenderFrame,
            OnKeyDown,
            OnKeyUp,
            OnMouseDown,
            OnMouseUp,
            OnMouseMove,
            OnMouseWheel,
            OnTextInput,
            OnResize,
            OnMove,
            SetAgentClientSize);

    /// <summary>Applies an agent-mode client size to local state and the underlying GLFW window.</summary>
    /// <param name="size">Requested client size.</param>
    private void SetAgentClientSize(Vec2u size)
    {
        state.ClientSize = size;
        base.ClientSize = state.ClientSize;
        state.ClientSize = base.ClientSize;
    }

    private static bool IsAgentEnvironmentPresent() => Environment.GetEnvironmentVariable(AgentEnvironmentVariable) is not null;

    private static float ReadAgentMonitorScale()
    {
        var value = Environment.GetEnvironmentVariable(AgentMonitorScaleEnvironmentVariable);
        if (string.IsNullOrWhiteSpace(value))
            return 1f;

        if (float.TryParse(
            value,
            System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture,
            out var scale))
        {
            return scale;
        }

        throw new InvalidOperationException($"{AgentMonitorScaleEnvironmentVariable} must be a finite positive number.");
    }
}
