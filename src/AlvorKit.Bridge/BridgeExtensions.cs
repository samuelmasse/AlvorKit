namespace AlvorKit;

/// <summary>Holds optional dev-only describers, spatial views, UI views, and frame capture adapters registered on a Bridge host.</summary>
internal class BridgeExtensions
{
    private readonly object sync = new();
    private readonly BridgeRuntimeExtensions runtime = new();
    private IBridgeEntDescriber[] describers = [];
    private IBridgeSpatialView[] spatialViews = [];
    private IBridgeUiView[] uiViews = [];
    private IBridgeUiAuditor[] uiAuditors = [];
    private IBridgeFrameCapture? frameCapture;
    private IBridgeUiInputDriver? uiInputDriver;

    /// <summary>Gets the runtime mutation, clock, action, GPU, perf, and section extension registry.</summary>
    internal BridgeRuntimeExtensions Runtime => runtime;

    /// <summary>Gets whether any framebuffer capture adapter is registered.</summary>
    internal bool HasFrameCapture => Volatile.Read(ref frameCapture) != null;

    /// <summary>Gets whether any spatial view adapter is registered.</summary>
    internal bool HasSpatialViews => Volatile.Read(ref spatialViews).Length > 0;

    /// <summary>Gets whether any UI view adapter is registered.</summary>
    internal bool HasUiViews => Volatile.Read(ref uiViews).Length > 0;

    /// <summary>Gets whether any UI auditor adapter is registered.</summary>
    internal bool HasUiAuditors => Volatile.Read(ref uiAuditors).Length > 0;

    /// <summary>Gets whether any per-Ent describer is registered.</summary>
    internal bool HasDescribers => Volatile.Read(ref describers).Length > 0;

    /// <summary>Registers an optional per-Ent metadata describer.</summary>
    internal void AddDescriber(IBridgeEntDescriber describer)
    {
        lock (sync)
            Volatile.Write(ref describers, [.. describers, describer]);
    }

    /// <summary>Registers an optional spatial camera and transform provider.</summary>
    internal void AddSpatialView(IBridgeSpatialView view)
    {
        lock (sync)
            Volatile.Write(ref spatialViews, [.. spatialViews, view]);
    }

    /// <summary>Registers an optional UI hierarchy and layout provider.</summary>
    internal void AddUiView(IBridgeUiView view)
    {
        lock (sync)
            Volatile.Write(ref uiViews, [.. uiViews, view]);
    }

    /// <summary>Registers an optional UI layout, typography, and focusability auditor.</summary>
    internal void AddUiAuditor(IBridgeUiAuditor auditor)
    {
        lock (sync)
            Volatile.Write(ref uiAuditors, [.. uiAuditors, auditor]);
    }

    /// <summary>Sets the optional framebuffer image capture adapter.</summary>
    internal void SetFrameCapture(IBridgeFrameCapture capture)
    {
        lock (sync)
            Volatile.Write(ref frameCapture, capture);
    }

    /// <summary>Sets the optional pointer input driver for semantic UI interaction endpoints.</summary>
    internal void SetUiInputDriver(IBridgeUiInputDriver driver)
    {
        lock (sync)
            Volatile.Write(ref uiInputDriver, driver);
    }

    /// <summary>Returns whether any registered UI view finds an active UI runtime directly on <paramref name="scope"/>.</summary>
    internal bool HasUi(InjectorScope scope)
    {
        var snapshot = Volatile.Read(ref uiViews);

        for (var i = 0; i < snapshot.Length; i++)
        {
            if (snapshot[i].HasUi(scope))
                return true;
        }

        return false;
    }

    /// <summary>Tries registered UI views in registration order until one captures <paramref name="scope"/>.</summary>
    internal bool TryCaptureUi(InjectorScope scope, out BridgeUiCapture capture)
    {
        var snapshot = Volatile.Read(ref uiViews);

        for (var i = 0; i < snapshot.Length; i++)
        {
            if (snapshot[i].TryCaptureUi(scope, out capture))
                return true;
        }

        capture = default;
        return false;
    }

    /// <summary>Tries registered UI auditors in registration order until one audits <paramref name="scope"/>.</summary>
    internal bool TryAuditUi(InjectorScope scope, out BridgeUiAuditReport report)
    {
        var snapshot = Volatile.Read(ref uiAuditors);

        for (var i = 0; i < snapshot.Length; i++)
        {
            if (snapshot[i].TryAuditUi(scope, out report))
                return true;
        }

        report = null!;
        return false;
    }

    /// <summary>Gets the registered semantic UI input driver when present.</summary>
    internal bool TryGetUiInputDriver(out IBridgeUiInputDriver driver)
    {
        var current = Volatile.Read(ref uiInputDriver);

        if (current != null)
        {
            driver = current;
            return true;
        }

        driver = null!;
        return false;
    }

    /// <summary>Tries registered describers in registration order until one describes <paramref name="ent"/>.</summary>
    internal bool TryDescribe(InjectorScope scope, Ent ent, out BridgeEntDescription description)
    {
        var snapshot = Volatile.Read(ref describers);

        for (var i = 0; i < snapshot.Length; i++)
        {
            if (snapshot[i].TryDescribe(scope, ent, out description))
                return true;
        }

        description = default;
        return false;
    }

    /// <summary>Classifies <paramref name="ent"/> using fast classifiers when implemented, falling back to full describers.</summary>
    internal bool TryClassify(
        InjectorScope scope,
        Ent ent,
        out BridgeEntClassification classification,
        out BridgeEntDescription description,
        out bool hasFullDescription)
    {
        var snapshot = Volatile.Read(ref describers);

        for (var i = 0; i < snapshot.Length; i++)
        {
            var describer = snapshot[i];

            if (describer is IBridgeEntClassifier classifier)
            {
                if (classifier.TryClassify(scope, ent, out classification))
                {
                    description = default;
                    hasFullDescription = false;
                    return true;
                }

                continue;
            }

            if (describer.TryDescribe(scope, ent, out description))
            {
                classification = new(description.Category ?? "", description.Relevance);
                hasFullDescription = true;
                return true;
            }
        }

        classification = default;
        description = default;
        hasFullDescription = false;
        return false;
    }

    /// <summary>Tries registered spatial views in order to capture camera pose and returns the matching view.</summary>
    internal bool TryCaptureCamera(InjectorScope scope, out IBridgeSpatialView view, out BridgeCameraSnapshot camera)
    {
        var snapshot = Volatile.Read(ref spatialViews);

        for (var i = 0; i < snapshot.Length; i++)
        {
            if (snapshot[i].TryCaptureCamera(scope, out camera))
            {
                view = snapshot[i];
                return true;
            }
        }

        view = null!;
        camera = default;
        return false;
    }

    /// <summary>Captures a downsampled framebuffer image when a capture adapter is registered.</summary>
    internal bool TryCaptureFrame(int maxWidth, out BridgeCapturedImage image)
    {
        var capture = Volatile.Read(ref frameCapture);

        if (capture != null)
            return capture.TryCapture(maxWidth, out image);

        image = default;
        return false;
    }

    /// <summary>Returns whether <paramref name="valueType"/> is editable via built-in or custom value parsers.</summary>
    internal bool CanParseValue(Type valueType) => runtime.CanParseValue(valueType);

    /// <summary>Returns enum member names for <paramref name="valueType"/> via built-in or custom value parsers, or null.</summary>
    internal string[]? GetEnumNames(Type valueType) => runtime.GetEnumNames(valueType);

    /// <summary>Attempts to parse <paramref name="json"/> into <paramref name="valueType"/>.</summary>
    internal bool TryParseValue(Type valueType, JsonElement json, out object? value, out string? error) =>
        runtime.TryParseValue(valueType, json, out value, out error);

    /// <summary>Notifies registered mutation hooks after a component write or unset succeeds.</summary>
    internal void NotifyEntMutated(InjectorScope scope, Ent ent, string componentName) =>
        runtime.NotifyEntMutated(scope, ent, componentName);

    /// <summary>Returns whether any GPU inspector finds live GPU layers directly on <paramref name="scope"/>.</summary>
    internal bool HasGpu(InjectorScope scope) => runtime.HasGpu(scope);

    /// <summary>Collects live GPU layers owned directly by <paramref name="scope"/>.</summary>
    internal void CollectGpuLayers(InjectorScope scope, List<BridgeGpuLayerInfo> layers) =>
        runtime.CollectGpuLayers(scope, layers);
}
