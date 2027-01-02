using System.Text.Json;

namespace AlvorKit;

/// <summary>Attaches AlvorBridge live inspection, mutation, clock, log, GPU, perf, eval, patch, and UI views to a root scope.</summary>
/// <param name="options">Loopback binding and session naming options for the bridge host.</param>
public class BridgeSetup(BridgeHostOptions options) : IRootSetup
{
    private readonly List<Action<RootScope, BridgeHost>> configurators = [];
    private Assembly? compilationAssembly = Assembly.GetEntryAssembly();

    /// <summary>Creates a bridge setup named from the entry assembly's <see cref="AssemblyTitleAttribute"/>.</summary>
    public BridgeSetup() : this(AppTitle.Current()) { }

    /// <summary>Creates a bridge setup using the default sequential loopback port range.</summary>
    public BridgeSetup(string name) : this(new BridgeHostOptions(name)) { }

    /// <summary>Creates a bridge setup targeting one exact loopback port (or zero for an OS-assigned ephemeral port).</summary>
    public BridgeSetup(string name, int port) : this(new BridgeHostOptions(name, port)) { }

    /// <summary>Registers a custom callback receiving the active <see cref="RootScope"/> and <see cref="BridgeHost"/>.</summary>
    public BridgeSetup WithHost(Action<RootScope, BridgeHost> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        configurators.Add(configure);
        return this;
    }

    /// <summary>Registers a dev-only Ent describer supplying rich labels, subtitles, categories, and relevance.</summary>
    public BridgeSetup WithDescriber(IBridgeEntDescriber describer)
    {
        ArgumentNullException.ThrowIfNull(describer);
        configurators.Add((_, host) => host.AddDescriber(describer));
        return this;
    }

    /// <summary>Registers a dev-only 3D spatial view supplying camera pose and Ent transforms.</summary>
    public BridgeSetup WithSpatialView(IBridgeSpatialView spatialView)
    {
        ArgumentNullException.ThrowIfNull(spatialView);
        configurators.Add((_, host) => host.AddSpatialView(spatialView));
        return this;
    }

    /// <summary>Registers a dev-only UI hierarchy and layout provider for the UI Debug View.</summary>
    public BridgeSetup WithUiView(IBridgeUiView uiView)
    {
        ArgumentNullException.ThrowIfNull(uiView);
        configurators.Add((_, host) => host.AddUiView(uiView));
        return this;
    }

    /// <summary>Registers a dev-only UI layout, typography, glyph, and focusability auditor.</summary>
    public BridgeSetup WithUiAuditor(IBridgeUiAuditor auditor)
    {
        ArgumentNullException.ThrowIfNull(auditor);
        configurators.Add((_, host) => host.AddUiAuditor(auditor));
        return this;
    }

    /// <summary>Registers a pointer input driver used by semantic UI interaction endpoints.</summary>
    public BridgeSetup WithUiInputDriver(IBridgeUiInputDriver driver)
    {
        ArgumentNullException.ThrowIfNull(driver);
        configurators.Add((_, host) => host.SetUiInputDriver(driver));
        return this;
    }

    /// <summary>Overrides the paired AlvorSense session identifier advertised in the Bridge discovery manifest.</summary>
    public BridgeSetup WithAlvorSenseSessionId(string? alvorSenseSessionId)
    {
        configurators.Add((_, host) => host.SetAlvorSenseSessionId(alvorSenseSessionId));
        return this;
    }

    /// <summary>Registers a custom component value parser for live Ent mutations.</summary>
    public BridgeSetup WithValueParser(IBridgeValueParser parser)
    {
        ArgumentNullException.ThrowIfNull(parser);
        configurators.Add((_, host) => host.AddValueParser(parser));
        return this;
    }

    /// <summary>Registers a post-edit hook notified after a live Ent component mutation succeeds.</summary>
    public BridgeSetup WithMutationHook(IBridgeEntMutationHook hook)
    {
        ArgumentNullException.ThrowIfNull(hook);
        configurators.Add((_, host) => host.AddMutationHook(hook));
        return this;
    }

    /// <summary>Registers the simulation clock controller for pause, single-step, and time-scale endpoints.</summary>
    public BridgeSetup WithClockControl(IBridgeClockControl clockControl)
    {
        ArgumentNullException.ThrowIfNull(clockControl);
        configurators.Add((_, host) => host.SetClockControl(clockControl));
        return this;
    }

    /// <summary>Registers a provider exposing discoverable typed dev actions.</summary>
    public BridgeSetup WithActionProvider(IBridgeActionProvider provider)
    {
        ArgumentNullException.ThrowIfNull(provider);
        configurators.Add((_, host) => host.AddActionProvider(provider));
        return this;
    }

    /// <summary>Registers a single delegate-backed dev action.</summary>
    public BridgeSetup WithAction(BridgeActionInfo info, Func<JsonElement, BridgeActionResult> handler)
    {
        ArgumentNullException.ThrowIfNull(info);
        ArgumentNullException.ThrowIfNull(handler);
        configurators.Add((_, host) => host.AddAction(info, handler));
        return this;
    }

    /// <summary>Registers a per-scope GPU resource inspector.</summary>
    public BridgeSetup WithGpuInspector(IBridgeGpuInspector inspector)
    {
        ArgumentNullException.ThrowIfNull(inspector);
        configurators.Add((_, host) => host.AddGpuInspector(inspector));
        return this;
    }

    /// <summary>Registers an extra runtime performance counter provider.</summary>
    public BridgeSetup WithPerfProvider(IBridgePerfProvider provider)
    {
        ArgumentNullException.ThrowIfNull(provider);
        configurators.Add((_, host) => host.AddPerfProvider(provider));
        return this;
    }

    /// <summary>Registers a custom runtime inspection section provider.</summary>
    public BridgeSetup WithSectionProvider(IBridgeSectionProvider provider)
    {
        ArgumentNullException.ThrowIfNull(provider);
        configurators.Add((_, host) => host.AddSectionProvider(provider));
        return this;
    }

    /// <summary>Overrides the primary compilation assembly whose references and global usings are exported for eval.</summary>
    public BridgeSetup WithCompilationAssembly(Assembly assembly)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        compilationAssembly = assembly;
        return this;
    }

    /// <summary>Adds an explicit global using clause exported by <c>GET /api/references</c>.</summary>
    public BridgeSetup WithGlobalUsing(string clause)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(clause);
        configurators.Add((_, host) => host.AddGlobalUsing(clause));
        return this;
    }

    /// <summary>Sets the frame heartbeat stall threshold before frozen-heartbeat eval commands are allowed to run.</summary>
    public BridgeSetup WithHeartbeatThreshold(TimeSpan threshold)
    {
        configurators.Add((_, host) => host.SetHeartbeatThreshold(threshold));
        return this;
    }

    /// <inheritdoc />
    public void Apply(RootScope root)
    {
        var graph = root.Get<InjectorScopeGraph>();
        graph.Label(root, options.Name);

        var framePump = new BridgeFramePump();
        var host = new BridgeHost(graph, options, framePump);

        if (compilationAssembly != null)
            host.SetCompilationAssembly(compilationAssembly);

        var patchEnabled = host.TryEnablePatchFromEnvironment(compilationAssembly, out var patchReason);

        if (patchEnabled)
            root.Get<Log>().Info("AlvorBridge Hot Patch enabled for {0}", compilationAssembly?.GetName().Name ?? options.Name);
        else if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("ALVORKIT_BRIDGE_PATCH_MANIFEST"))
            || !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("ALVORKIT_SOURCE_UPDATE_MANIFEST")))
            root.Get<Log>().Warn("AlvorBridge Hot Patch unavailable: {0}", patchReason ?? "unknown reason");

        for (var i = 0; i < configurators.Count; i++)
            configurators[i](root, host);

        host.AddDescriber(new BridgeEngineUiDescriber());
        host.AddValueParser(new BridgeEngineValueParser());
        host.AddGpuInspector(new BridgeEngineGpuInspector());

        var canvas = FindInstance<RootCanvas>(root);
        var mouse = FindInstance<RootMouse>(root);
        var uiView = new BridgeEngineUiView(canvas, mouse);
        var uiAuditor = new BridgeEngineUiAuditor();
        host.AddUiView(uiView);
        host.AddUiAuditor(uiAuditor);

        if (canvas != null && TryResolve<IFramebufferCapture>(root, out var capture))
            host.SetFrameCapture(new BridgeEngineFrameCapture(capture!, canvas));

        root.Add(framePump);
        root.Add(host);

        var script = root.Get<RootBridgeScript>();

        if (canvas != null && TryResolve<WindowLoop>(root, out var window))
            script.AttachWindow(window!);

        if (TryResolve<IWindowHost>(root, out var windowHost) && windowHost is IAgentWindowHost agentHost)
        {
            agentHost.SetUiLocator(new BridgeAgentUiLocator(graph, uiView, uiAuditor));
            agentHost.SetLiveEventSink(new BridgeAgentLiveEventSink(host, canvas));
            host.SetUiInputDriver(new BridgeAgentUiInputDriver(agentHost));
            script.AttachAgentWindow(agentHost);
        }

        root.Get<RootScripts>().Add(script);
    }

    private static T? FindInstance<T>(RootScope root) where T : class
    {
        foreach (var entry in root.SnapshotInstances())
        {
            if (entry.Instance is T found)
                return found;
        }

        return null;
    }

    private static bool TryResolve<T>(RootScope root, out T? service) where T : class
    {
        try
        {
            service = root.Get<T>();
            return true;
        }
        catch (InjectorException)
        {
            service = null;
            return false;
        }
    }
}
