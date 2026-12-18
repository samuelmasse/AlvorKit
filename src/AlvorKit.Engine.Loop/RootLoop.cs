namespace AlvorKit;

/// <summary>Starts an AlvorKit game root scope and wires it to a GLFW window and graphics host.</summary>
[ExcludeFromCodeCoverage]
public static class RootLoop
{
    internal const string AudioSilentEnvironmentVariable = "ALVORKIT_AUDIO_SILENT";

    /// <summary>Starts a GLFW host using the supplied graphics host, applying setups before creating the first state.</summary>
    public static void Run<TState>(IGraphicsHost graphicsHost, params ReadOnlySpan<IRootSetup> setups) where TState : State =>
        Run(typeof(TState), graphicsHost, setups);

    /// <summary>Configures the root scope before applying setups and creating the first state.</summary>
    public static void Run<TState>(
        IGraphicsHost graphicsHost,
        ReadOnlySpan<IRootSetup> setups,
        Action<RootScope> configureRoot) where TState : State =>
        Run(typeof(TState), graphicsHost, setups, configureRoot);

    /// <summary>Starts a GLFW host using the supplied graphics host, applying setups before creating the requested state.</summary>
    public static void Run(Type bootState, IGraphicsHost graphicsHost, params ReadOnlySpan<IRootSetup> setups) =>
        Run(bootState, graphicsHost, setups, static _ => { });

    /// <summary>Configures the root scope before applying setups and creating the requested state.</summary>
    public static void Run(
        Type bootState,
        IGraphicsHost graphicsHost,
        ReadOnlySpan<IRootSetup> setups,
        Action<RootScope> configureRoot)
    {
        using var host = RootHost.Start();

        ConfigureProcess();
        var glfw = CreateGlfw(graphicsHost);
        ConfigureGlfw(glfw, graphicsHost);

        var title = AppTitle.Current();
        var nativeWindow = CreateNativeWindow(glfw, title);
        RunGlfwWindow(glfw, nativeWindow, title, graphicsHost, host, bootState, setups, configureRoot);
        glfw.DestroyWindow(nativeWindow);
        glfw.Terminate();
    }

    internal static void LoadState(RootScope root, Type bootState, ReadOnlySpan<IRootSetup> setups)
    {
        foreach (var setup in setups)
            setup.Apply(root);

        root.Get<RootState>().Current = (State)root.New(bootState);
    }

    internal static Ma CreateAudioBackend()
    {
        var backend = new MaBackend();
        return IsAudioSilentEnvironmentEnabled() ? new AgentSilentMa(backend) : backend;
    }

    private static void RunLoop(
        WindowLoop window,
        RootScope root,
        Type bootState,
        ReadOnlySpan<IRootSetup> setups,
        Action<RootScope> configureRoot)
    {
        configureRoot(root);
        root.Add(new RootFiles(root.Get<RootFs>(), [AppContext.BaseDirectory]));
        LoadState(root, bootState, setups);

        var engine = StartEngine(root);
        ConnectEngine(window, engine);
        window.Run();
    }

    private static void ConfigureProcess()
    {
        EnableDedicatedGpu.Run();
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
        CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.InvariantCulture;
        GCSettings.LatencyMode = GCLatencyMode.SustainedLowLatency;
    }

    private static GlfwBackend CreateGlfw(IGraphicsHost graphicsHost)
    {
        var glfw = new GlfwBackend();
        graphicsHost.PrepareGlfw(glfw);

        if (!glfw.Init())
            throw new InvalidOperationException("Failed to initialize GLFW.");

        return glfw;
    }

    private static void ConfigureGlfw(GlfwBackend glfw, IGraphicsHost graphicsHost)
    {
        graphicsHost.ConfigureWindow(glfw);
        glfw.WindowHint(GlfwWindowHint.Visible, false);

        if (IsAgentEnvironmentPresent())
        {
            glfw.WindowHint(GlfwWindowHint.Decorated, false);
            glfw.WindowHint(GlfwWindowHint.Focused, false);
            glfw.WindowHint(GlfwWindowHint.FocusOnShow, false);
        }
    }

    private static GlfwWindow CreateNativeWindow(GlfwBackend glfw, string title)
    {
        var primaryMonitor = glfw.GetPrimaryMonitor();
        glfw.GetMonitorWorkarea(primaryMonitor, out var workX, out var workY, out var workWidth, out var workHeight);
        var width = Math.Max(1, workWidth / 4 * 3);
        var height = Math.Max(1, workHeight / 4 * 3);
        var window = glfw.CreateWindow(width, height, title, default, default);

        if (window == default)
            throw new InvalidOperationException("Failed to create the GLFW window.");

        if (!IsAgentEnvironmentPresent())
            CenterNativeWindow(glfw, window, (workX, workY), (workWidth, workHeight));

        return window;
    }

    private static void CenterNativeWindow(GlfwBackend glfw, GlfwWindow window, Vec2i workPosition, Vec2i workSize)
    {
        glfw.GetWindowFrameSize(window, out var left, out var top, out var right, out var bottom);
        var frame = new WindowFrameInsets(Math.Max(0, left), Math.Max(0, top), Math.Max(0, right), Math.Max(0, bottom));
        var centered = WindowConfigMath.CenterDefault(workPosition, workSize, frame);
        glfw.SetWindowSize(window, centered.ClientSize.X, centered.ClientSize.Y);
        glfw.SetWindowPos(window, centered.ClientPosition.X, centered.ClientPosition.Y);
    }

    private static void RunGlfwWindow(
        GlfwBackend glfw,
        GlfwWindow nativeWindow,
        string title,
        IGraphicsHost graphicsHost,
        RootHost host,
        Type bootState,
        ReadOnlySpan<IRootSetup> setups,
        Action<RootScope> configureRoot)
    {
        var injector = host.Injector;
        var root = host.Root;
        var audio = CreateAudioBackend();
        injector.Add<Ft>(new FtBackend());
        injector.Add<Ma>(audio);
        injector.Add<Glfw>(glfw);
        injector.Add(nativeWindow);

        using var session = graphicsHost.Initialize(glfw, nativeWindow, injector, root);
        using var fileDialogs = new GlfwFileDialogHost(glfw, nativeWindow);
        using var windowHost = new AgentGlfwWindowHost(glfw, nativeWindow, session, session, audio as IOfflineAudioSinkHost);
        windowHost.Title = title;
        ApplyOptimalDisplayDefaults(windowHost);
        RootWindowIcon.Apply(windowHost);
        var window = new WindowLoop(windowHost);

        injector.Add<IGraphicsSession>(session);
        injector.Add<IGraphics2DBackend>(session.Graphics2D);
        injector.Add<IFramebufferCapture>(session);
        injector.Add<IWindowHost>(windowHost);
        injector.Add(window);
        ConfigureWindowServices(root, window, fileDialogs, session.Graphics2D);
        RunLoop(window, root, bootState, setups, configureRoot);
    }

    private static void ApplyOptimalDisplayDefaults(IWindowHost windowHost)
    {
        var (vsync, maxFps, bgMaxFps) = WindowScreen.ResolveOptimalDefaults();
        windowHost.VSyncMode = vsync;
        windowHost.MaxFps = maxFps;
        windowHost.BackgroundMaxFps = bgMaxFps;
    }

    private static void ConfigureWindowServices(
        RootScope root,
        WindowLoop window,
        IFileDialogHost fileDialogs,
        IGraphics2DBackend graphics2D)
    {
        var actions = new RootInputActions(window);
        root.With(new RootCanvas(window))
            .With(actions)
            .With(new RootInputPrompts(actions))
            .With(new RootControlsMenu(actions))
            .With(new RootGamepads(window))
            .With(new RootInput(window))
            .With(new RootKeyboard(window))
            .With(new RootMouse(window))
            .With(new RootFileDialogs(fileDialogs))
            .With(new RootScreen(window))
            .With(new RootSprites(new(graphics2D)));
    }

    private static RootEngine StartEngine(RootScope root)
    {
        var engine = root.Get<RootEngine>();
        engine.Load();
        return engine;
    }

    private static void ConnectEngine(WindowLoop window, RootEngine engine)
    {
        window.Update += engine.Update;
        window.Frame += engine.Frame;
        window.Render += engine.Render;
        window.Unload += engine.Unload;
    }

    internal static bool IsAgentEnvironmentPresent() =>
        Environment.GetEnvironmentVariable(AgentGlfwWindowHost.AgentEnvironmentVariable) != null;

    private static bool IsAudioSilentEnvironmentEnabled()
    {
        var value = Environment.GetEnvironmentVariable(AudioSilentEnvironmentVariable);

        if (value != null)
            return value != "0";

        return IsAgentEnvironmentPresent();
    }
}
