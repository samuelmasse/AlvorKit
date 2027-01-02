namespace AlvorKit;

/// <inheritdoc cref="BridgeHost"/>
public partial class BridgeHost
{
    /// <summary>Registers an optional dev-only per-Ent describer for rich labels, subtitles, categories, and relevance.</summary>
    public void AddDescriber(IBridgeEntDescriber describer)
    {
        ArgumentNullException.ThrowIfNull(describer);
        extensions.AddDescriber(describer);
    }

    /// <summary>Registers an optional dev-only 3D camera and Ent transform provider for Player POV and Freecam views.</summary>
    public void AddSpatialView(IBridgeSpatialView spatialView)
    {
        ArgumentNullException.ThrowIfNull(spatialView);
        extensions.AddSpatialView(spatialView);
    }

    /// <summary>Registers an optional dev-only UI hierarchy and layout provider for the UI Debug View.</summary>
    public void AddUiView(IBridgeUiView uiView)
    {
        ArgumentNullException.ThrowIfNull(uiView);
        extensions.AddUiView(uiView);
    }

    /// <summary>Registers an optional dev-only UI layout, typography, glyph, and focusability auditor.</summary>
    public void AddUiAuditor(IBridgeUiAuditor auditor)
    {
        ArgumentNullException.ThrowIfNull(auditor);
        extensions.AddUiAuditor(auditor);
    }

    /// <summary>Registers an optional pointer input driver used by semantic UI interaction endpoints.</summary>
    public void SetUiInputDriver(IBridgeUiInputDriver driver)
    {
        ArgumentNullException.ThrowIfNull(driver);
        extensions.SetUiInputDriver(driver);
    }

    /// <summary>Sets or updates the paired AlvorSense session identifier advertised in the discovery manifest.</summary>
    public void SetAlvorSenseSessionId(string? alvorSenseSessionId)
    {
        var normalized = string.IsNullOrWhiteSpace(alvorSenseSessionId) ? null : alvorSenseSessionId.Trim();
        runtime.AlvorSenseSessionId = normalized;

        if (runtime.Session != null && Volatile.Read(ref runtime.Disposed) == 0)
        {
            var updated = runtime.Session with { AlvorSenseSessionId = normalized };
            runtime.Session = updated;
            BridgeListener.WriteManifest(updated);
        }
    }

    /// <summary>Registers an optional framebuffer capture adapter for live Player POV backdrop rendering.</summary>
    public void SetFrameCapture(IBridgeFrameCapture frameCapture)
    {
        ArgumentNullException.ThrowIfNull(frameCapture);
        extensions.SetFrameCapture(frameCapture);
    }

    /// <summary>Registers a custom component value parser for live Ent mutations.</summary>
    public void AddValueParser(IBridgeValueParser parser)
    {
        ArgumentNullException.ThrowIfNull(parser);
        extensions.Runtime.AddValueParser(parser);
    }

    /// <summary>Registers a post-edit hook notified after a live Ent component mutation succeeds.</summary>
    public void AddMutationHook(IBridgeEntMutationHook hook)
    {
        ArgumentNullException.ThrowIfNull(hook);
        extensions.Runtime.AddMutationHook(hook);
    }

    /// <summary>Registers the optional simulation clock controller for pause, single-step, and time-scale endpoints.</summary>
    public void SetClockControl(IBridgeClockControl clockControl)
    {
        ArgumentNullException.ThrowIfNull(clockControl);
        extensions.Runtime.SetClockControl(clockControl);
    }

    /// <summary>Registers a provider exposing discoverable dev actions.</summary>
    public void AddActionProvider(IBridgeActionProvider provider)
    {
        ArgumentNullException.ThrowIfNull(provider);
        extensions.Runtime.AddActionProvider(provider);
    }

    /// <summary>Registers a single delegate-backed dev action.</summary>
    public void AddAction(BridgeActionInfo info, Func<JsonElement, BridgeActionResult> handler)
    {
        ArgumentNullException.ThrowIfNull(info);
        ArgumentNullException.ThrowIfNull(handler);
        extensions.Runtime.AddActionProvider(new BridgeDelegateActionProvider(info, handler));
    }

    /// <summary>Registers a per-scope GPU resource inspector.</summary>
    public void AddGpuInspector(IBridgeGpuInspector inspector)
    {
        ArgumentNullException.ThrowIfNull(inspector);
        extensions.Runtime.AddGpuInspector(inspector);
    }

    /// <summary>Registers an optional extra performance counter provider.</summary>
    public void AddPerfProvider(IBridgePerfProvider provider)
    {
        ArgumentNullException.ThrowIfNull(provider);
        extensions.Runtime.AddPerfProvider(provider);
    }

    /// <summary>Registers a custom runtime inspection section provider.</summary>
    public void AddSectionProvider(IBridgeSectionProvider provider)
    {
        ArgumentNullException.ThrowIfNull(provider);
        extensions.Runtime.AddSectionProvider(provider);
    }

    /// <summary>Records one runtime log entry into the live log ring buffer and notifies SSE subscribers.</summary>
    public void RecordLog(DateTimeOffset timestampUtc, string level, string? file, int? line, string message) =>
        telemetry.Logs.Record(timestampUtc, level, file, line, message);

    /// <summary>Records one completed frame timing and allocation sample into the rolling performance buffer.</summary>
    public void RecordFramePerf(double frameMs, double updateMs, double renderMs, double audioMs, long allocBytes) =>
        telemetry.Perf.RecordFrame(frameMs, updateMs, renderMs, audioMs, allocBytes);

    /// <summary>Publishes a live SSE <c>frame</c> event notifying subscribers that a fresh framebuffer is available.</summary>
    public void PublishFrameEvent(BridgeFrameEvent payload)
    {
        ArgumentNullException.ThrowIfNull(payload);
        telemetry.LiveEvents.Record("frame", payload);
    }

    /// <summary>Publishes a live SSE <c>audit</c> event carrying the latest UI layout audit report.</summary>
    public void PublishAuditEvent(BridgeUiAuditReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        telemetry.LiveEvents.Record("audit", report);
    }

    /// <summary>Publishes a live SSE <c>interaction</c> event describing an executed semantic UI action.</summary>
    public void PublishInteractionEvent(BridgeInteractionEvent payload)
    {
        ArgumentNullException.ThrowIfNull(payload);
        telemetry.LiveEvents.Record("interaction", payload);
    }

    /// <summary>Publishes a named custom live telemetry event over <c>GET /api/events</c>.</summary>
    public void PublishLiveEvent(string eventName, object payload) =>
        telemetry.LiveEvents.Record(eventName, payload);

    /// <summary>Sets the primary dev assembly whose references and global usings are exported for eval.</summary>
    public void SetCompilationAssembly(Assembly assembly)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        telemetry.Code.SetCompilationAssembly(assembly);
    }

    /// <summary>Adds an explicit global using clause exported by <c>GET /api/references</c>.</summary>
    public void AddGlobalUsing(string clause)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(clause);
        telemetry.Code.AddGlobalUsing(clause);
    }

    /// <summary>Configures the elapsed frame-stall threshold before frozen-heartbeat eval commands are allowed to run.</summary>
    public void SetHeartbeatThreshold(TimeSpan threshold) => telemetry.Code.Heartbeat.SetThreshold(threshold);

    /// <summary>Records one allocation-free main-thread frame heartbeat safe-point.</summary>
    public void BeatHeartbeat() => telemetry.Code.Heartbeat.Beat();

    /// <summary>Attempts to enable Debug EnC hot patching from the editable launch manifest environment variable.</summary>
    public bool TryEnablePatchFromEnvironment(Assembly? preferredAssembly, out string? disabledReason)
    {
        if (BridgePatchEnvironment.TryCreateLedger(preferredAssembly, out var ledger, out disabledReason) && ledger != null)
        {
            telemetry.Code.SetPatchLedger(ledger);
            return true;
        }

        if (disabledReason != null)
            telemetry.Code.SetPatchDisabledReason(disabledReason);

        return false;
    }

    /// <summary>Installs a verified hot-patch ledger directly for deterministic unit testing.</summary>
    internal void SetPatchLedgerForTest(BridgePatchLedger ledger) => telemetry.Code.SetPatchLedger(ledger);
}
