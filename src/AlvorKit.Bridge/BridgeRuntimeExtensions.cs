namespace AlvorKit;

/// <summary>Holds mutation, clock, action, GPU, perf, and custom section providers registered on a Bridge host.</summary>
internal class BridgeRuntimeExtensions
{
    private readonly Lock sync = new();
    private readonly List<IBridgeValueParser> valueParsers = [];
    private readonly List<IBridgeEntMutationHook> mutationHooks = [];
    private readonly List<IBridgeActionProvider> actionProviders = [];
    private readonly List<IBridgeGpuInspector> gpuInspectors = [];
    private readonly List<IBridgePerfProvider> perfProviders = [];
    private readonly List<IBridgeSectionProvider> sectionProviders = [];
    private IBridgeClockControl? clockControl;

    /// <summary>Gets whether a simulation clock controller is registered.</summary>
    internal bool HasClock
    {
        get
        {
            lock (sync)
                return clockControl != null;
        }
    }

    /// <summary>Gets whether at least one dev action provider is registered.</summary>
    internal bool HasActions
    {
        get
        {
            lock (sync)
                return actionProviders.Count > 0;
        }
    }

    /// <summary>Registers a custom component value parser.</summary>
    internal void AddValueParser(IBridgeValueParser parser) { lock (sync) valueParsers.Add(parser); }

    /// <summary>Registers a post-edit Ent mutation notification hook.</summary>
    internal void AddMutationHook(IBridgeEntMutationHook hook) { lock (sync) mutationHooks.Add(hook); }

    /// <summary>Sets the optional simulation clock controller.</summary>
    internal void SetClockControl(IBridgeClockControl control) { lock (sync) clockControl = control; }

    /// <summary>Registers a dev action provider.</summary>
    internal void AddActionProvider(IBridgeActionProvider provider) { lock (sync) actionProviders.Add(provider); }

    /// <summary>Registers a per-scope GPU resource inspector.</summary>
    internal void AddGpuInspector(IBridgeGpuInspector inspector) { lock (sync) gpuInspectors.Add(inspector); }

    /// <summary>Registers an extra perf counter provider.</summary>
    internal void AddPerfProvider(IBridgePerfProvider provider) { lock (sync) perfProviders.Add(provider); }

    /// <summary>Registers a custom runtime inspection section provider.</summary>
    internal void AddSectionProvider(IBridgeSectionProvider provider) { lock (sync) sectionProviders.Add(provider); }

    /// <summary>Returns whether <paramref name="valueType"/> is editable via built-in or registered custom parsers.</summary>
    internal bool CanParseValue(Type valueType)
    {
        if (BridgeValueParser.IsBuiltInEditable(valueType))
            return true;

        IBridgeValueParser[] snapshot;
        lock (sync) snapshot = [.. valueParsers];

        for (var i = 0; i < snapshot.Length; i++)
        {
            if (snapshot[i].CanParse(valueType))
                return true;
        }

        return false;
    }

    /// <summary>Returns enum member names for <paramref name="valueType"/> via built-in or custom value parsers, or null.</summary>
    internal string[]? GetEnumNames(Type valueType)
    {
        var builtIn = BridgeValueParser.GetEnumNames(valueType);

        if (builtIn != null)
            return builtIn;

        IBridgeValueParser[] snapshot;
        lock (sync) snapshot = [.. valueParsers];

        for (var i = 0; i < snapshot.Length; i++)
        {
            if (snapshot[i].CanParse(valueType))
                return snapshot[i].GetEnumNames(valueType);
        }

        return null;
    }

    /// <summary>Attempts to parse <paramref name="json"/> into <paramref name="valueType"/> using custom or built-in parsers.</summary>
    internal bool TryParseValue(Type valueType, JsonElement json, out object? value, out string? error)
    {
        IBridgeValueParser[] snapshot;
        lock (sync) snapshot = [.. valueParsers];

        for (var i = 0; i < snapshot.Length; i++)
        {
            if (snapshot[i].CanParse(valueType))
                return snapshot[i].TryParse(valueType, json, out value, out error);
        }

        return BridgeValueParser.TryParseBuiltIn(valueType, json, out value, out error);
    }

    /// <summary>Invokes registered mutation hooks after a component write or unset succeeds.</summary>
    internal void NotifyEntMutated(InjectorScope scope, Ent ent, string componentName)
    {
        IBridgeEntMutationHook[] snapshot;
        lock (sync) snapshot = [.. mutationHooks];

        for (var i = 0; i < snapshot.Length; i++)
            snapshot[i].OnEntMutated(scope, ent, componentName);
    }

    /// <summary>Reads the current simulation clock state, or <see cref="BridgeClockState.Unavailable"/> if unregistered.</summary>
    internal BridgeClockState ReadClock()
    {
        IBridgeClockControl? control;
        lock (sync) control = clockControl;
        return control != null ? control.ReadState() : BridgeClockState.Unavailable;
    }

    /// <summary>Applies <paramref name="command"/> to the registered clock controller, returning null if unregistered.</summary>
    internal BridgeClockState? ApplyClock(BridgeClockCommand command)
    {
        IBridgeClockControl? control;
        lock (sync) control = clockControl;
        return control?.Apply(command);
    }

    /// <summary>Collects all currently available dev action descriptors.</summary>
    internal BridgeActionInfo[] CollectActions()
    {
        IBridgeActionProvider[] snapshot;
        lock (sync) snapshot = [.. actionProviders];

        var list = new List<BridgeActionInfo>();

        for (var i = 0; i < snapshot.Length; i++)
            snapshot[i].CollectActions(list);

        return [.. list];
    }

    /// <summary>Invokes the first provider owning <paramref name="name"/>.</summary>
    internal bool TryInvokeAction(string name, JsonElement args, out BridgeActionResult result)
    {
        IBridgeActionProvider[] snapshot;
        lock (sync) snapshot = [.. actionProviders];

        for (var i = 0; i < snapshot.Length; i++)
        {
            if (snapshot[i].TryInvoke(name, args, out result))
                return true;
        }

        result = null!;
        return false;
    }

    /// <summary>Returns whether any GPU inspector finds live GPU layers directly on <paramref name="scope"/>.</summary>
    internal bool HasGpu(InjectorScope scope)
    {
        IBridgeGpuInspector[] snapshot;
        lock (sync) snapshot = [.. gpuInspectors];

        for (var i = 0; i < snapshot.Length; i++)
        {
            if (snapshot[i].HasGpu(scope))
                return true;
        }

        return false;
    }

    /// <summary>Collects live GPU layer summaries owned directly by <paramref name="scope"/>.</summary>
    internal void CollectGpuLayers(InjectorScope scope, List<BridgeGpuLayerInfo> layers)
    {
        IBridgeGpuInspector[] snapshot;
        lock (sync) snapshot = [.. gpuInspectors];

        for (var i = 0; i < snapshot.Length; i++)
            snapshot[i].CollectLayers(scope, layers);
    }

    /// <summary>Collects optional game-specific performance counters from registered providers.</summary>
    internal Dictionary<string, object?>? CollectExtraPerf()
    {
        IBridgePerfProvider[] snapshot;
        lock (sync) snapshot = [.. perfProviders];

        if (snapshot.Length == 0)
            return null;

        var extra = new Dictionary<string, object?>(StringComparer.Ordinal);

        for (var i = 0; i < snapshot.Length; i++)
            snapshot[i].CollectExtra(extra);

        return extra.Count > 0 ? extra : null;
    }

    /// <summary>Collects custom inspection section descriptors available on <paramref name="scope"/>.</summary>
    internal BridgeSectionInfo[] CollectSections(InjectorScope scope)
    {
        IBridgeSectionProvider[] snapshot;
        lock (sync) snapshot = [.. sectionProviders];

        var list = new List<BridgeSectionInfo>();

        for (var i = 0; i < snapshot.Length; i++)
            snapshot[i].CollectSections(scope, list);

        return [.. list];
    }

    /// <summary>Inspects custom section <paramref name="sectionName"/> on <paramref name="scope"/>.</summary>
    internal bool TryInspectSection(InjectorScope scope, long scopeId, string sectionName, out BridgeSectionData data)
    {
        IBridgeSectionProvider[] snapshot;
        lock (sync) snapshot = [.. sectionProviders];

        for (var i = 0; i < snapshot.Length; i++)
        {
            if (snapshot[i].TryInspect(scope, scopeId, sectionName, out data))
                return true;
        }

        data = null!;
        return false;
    }
}
