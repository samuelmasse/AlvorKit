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

        var nativeWindow = CreateNativeWindow(glfw);
        RunGlfwWindow(glfw, nativeWindow, graphicsHost, host, bootState, setups, configureRoot);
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

    private static GlfwWindow CreateNativeWindow(GlfwBackend glfw)
    {
        var (width, height) = GetWindowSize(glfw);
        var window = glfw.CreateWindow(width, height, "Window", default, default);

        if (window == default)
            throw new InvalidOperationException("Failed to create the GLFW window.");

        return window;
    }

    private static void RunGlfwWindow(
        GlfwBackend glfw,
        GlfwWindow nativeWindow,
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
        var window = new WindowLoop(windowHost);

        injector.Add<IGraphicsSession>(session);
        injector.Add<IGraphics2DBackend>(session.Graphics2D);
        injector.Add<IFramebufferCapture>(session);
        injector.Add<IWindowHost>(windowHost);
        injector.Add(window);
        ConfigureWindowServices(root, window, fileDialogs, session.Graphics2D);
        injector.Handler(root.Get<RootControlListInjector>());
        RunLoop(window, root, bootState, setups, configureRoot);
    }

    private static (int Width, int Height) GetWindowSize(GlfwBackend glfw)
    {
        var primaryMonitor = glfw.GetPrimaryMonitor();
        glfw.GetMonitorWorkarea(primaryMonitor, out _, out _, out var width, out var height);
        return (width / 4 * 3, height / 4 * 3);
    }

    private static void ConfigureWindowServices(
        RootScope root,
        WindowLoop window,
        IFileDialogHost fileDialogs,
        IGraphics2DBackend graphics2D)
    {
        root.With(new RootCanvas(window))
            .With(new RootControls(window))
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

    private static bool IsAgentEnvironmentPresent() =>
        Environment.GetEnvironmentVariable(AgentGlfwWindowHost.AgentEnvironmentVariable) != null;

    private static bool IsAudioSilentEnvironmentEnabled()
    {
        var value = Environment.GetEnvironmentVariable(AudioSilentEnvironmentVariable);

        if (value != null)
            return value != "0";

        return IsAgentEnvironmentPresent();
    }
}
