namespace AlvorKit;

/// <summary>Dispatches authenticated loopback GET requests for <see cref="BridgeHost"/>.</summary>
/// <param name="graph">Tracked scope graph inspected by HTTP endpoints.</param>
/// <param name="telemetry">Shared timeline, Ent ID, log, perf, and diff buffers.</param>
/// <param name="extensions">Optional describer, spatial, UI, GPU, clock, action, and section extensions.</param>
/// <param name="framePump">Optional frame-thread marshalling pump for live ECS and GPU reads.</param>
internal class BridgeRouteDispatcher(
    InjectorScopeGraph graph,
    BridgeTelemetry telemetry,
    BridgeExtensions extensions,
    BridgeFramePump? framePump)
{
    private const string UiCspHeader =
        "Content-Security-Policy: default-src 'self' 'unsafe-inline'; img-src 'self' data: blob:; connect-src 'self'\r\n";
    private const int DefaultFrameWidth = 1280;
    private const int MinFrameWidth = 64;
    private const int MaxFrameWidth = 1920;
    private const int MaxFrameWarmupAttempts = 4;

    /// <summary>Routes one validated GET request and writes its HTTP response.</summary>
    internal Task RouteGetAsync(
        Stream stream,
        BridgeHttpRequest request,
        BridgeSessionManifest active,
        CancellationToken cancellationToken)
    {
        if (BridgeRouter.TryParseScopeServices(request.Path, out var servicesScopeId))
            return WriteScopeServicesAsync(stream, servicesScopeId, cancellationToken);

        if (BridgeRouter.TryParseScopeEnts(request.Path, out var entsScopeId))
        {
            var filter = BridgeEntFilter.Parse(request);
            return WriteFrameInspectedAsync(
                stream,
                () => BridgeEntInspector.InspectScopeEnts(graph, telemetry.EntTable, extensions, entsScopeId, filter),
                $"Unknown scope id '{entsScopeId}'.",
                cancellationToken);
        }

        if (BridgeRouter.TryParseScopeSpatial(request.Path, out var spatialScopeId))
        {
            var filter = BridgeEntFilter.Parse(request);
            return WriteFrameInspectedAsync(
                stream,
                () => BridgeSpatialInspector.InspectSpatial(graph, telemetry.EntTable, extensions, spatialScopeId, filter),
                $"Unknown scope id '{spatialScopeId}'.",
                cancellationToken);
        }

        if (BridgeRouter.TryParseScopeUi(request.Path, out var uiScopeId))
        {
            return WriteFrameInspectedAsync(
                stream,
                () => BridgeUiInspector.InspectUi(graph, telemetry.EntTable, extensions, uiScopeId),
                $"Unknown scope id '{uiScopeId}'.",
                cancellationToken);
        }

        if (BridgeRouter.TryParseScopeGpu(request.Path, out var gpuScopeId))
        {
            return WriteFrameInspectedAsync(
                stream,
                () => BridgeGpuInspector.InspectScope(graph, extensions, gpuScopeId),
                $"Unknown scope id '{gpuScopeId}'.",
                cancellationToken);
        }

        if (BridgeRouter.TryParseScopeSections(request.Path, out var sectionsScopeId))
        {
            return WriteFrameInspectedAsync(
                stream,
                () => InspectScopeSections(sectionsScopeId),
                $"Unknown scope id '{sectionsScopeId}'.",
                cancellationToken);
        }

        if (BridgeRouter.TryParseScopeSectionDetail(request.Path, out var secScopeId, out var sectionName))
        {
            return WriteFrameInspectedAsync(
                stream,
                () => InspectSectionDetail(secScopeId, sectionName),
                $"Unknown section '{sectionName}' on scope '{secScopeId}'.",
                cancellationToken);
        }

        if (BridgeRouter.TryParseScopeFrame(request.Path, out var frameScopeId))
            return WriteFrameCaptureAsync(stream, frameScopeId, request, cancellationToken);

        if (BridgeRouter.TryParseScopeEntDetail(request.Path, out var detailScopeId, out var entId))
        {
            return WriteFrameInspectedAsync(
                stream,
                () => BridgeEntInspector.InspectEnt(graph, telemetry.EntTable, extensions, detailScopeId, entId),
                $"Unknown or disposed Ent '{entId}' in scope '{detailScopeId}'.",
                cancellationToken);
        }

        return RouteTopLevelAsync(stream, request, active, cancellationToken);
    }

    private Task RouteTopLevelAsync(
        Stream stream,
        BridgeHttpRequest request,
        BridgeSessionManifest active,
        CancellationToken cancellationToken) =>
        request.Path switch
        {
            "/" or "/index.html" => BridgeHttp.WriteResponseAsync(
                stream, 200, "OK", "text/html; charset=utf-8", BridgeUiPage.RenderHtml(active.Token), UiCspHeader, cancellationToken),
            "/api/session" => BridgeHttp.WriteJsonAsync(
                stream, 200, "OK", BridgeSessionSummary.From(active, extensions, telemetry), cancellationToken),
            "/api/scopes" => BridgeHttp.WriteJsonAsync(
                stream, 200, "OK", BridgeScopeGraph.From(graph, graph.Snapshot(request.HasQueryFlag("ended"))), cancellationToken),
            "/api/timeline" => BridgeHttp.WriteJsonAsync(
                stream, 200, "OK", telemetry.ScopeLog.SnapshotSince(request.GetQueryInt64("since"), request.HasQueryFlag("services")),
                cancellationToken),
            "/api/logs" => BridgeHttp.WriteJsonAsync(
                stream, 200, "OK", telemetry.Logs.Query(
                    request.GetQueryInt64("since"), request.GetQueryString("level"), request.GetQueryString("q"),
                    (int)request.GetQueryInt64("limit")),
                cancellationToken),
            "/api/references" => BridgeHttp.WriteJsonAsync(
                stream, 200, "OK", telemetry.Code.CreateReferenceManifest(), cancellationToken),
            "/api/heartbeat" => BridgeHttp.WriteJsonAsync(
                stream, 200, "OK", telemetry.Code.Heartbeat.Snapshot(), cancellationToken),
            "/api/patch" => BridgeHttp.WriteJsonAsync(
                stream, 200, "OK", telemetry.Code.PatchCapabilities(), cancellationToken),
            "/api/clock" => WriteFrameInspectedAsync(stream, () => extensions.Runtime.ReadClock(), "Clock unavailable.", cancellationToken),
            "/api/actions" => WriteFrameInspectedAsync(
                stream, () => new { actions = extensions.Runtime.CollectActions() }, "Actions unavailable.", cancellationToken),
            "/api/perf" => WriteFrameInspectedAsync(
                stream, () => telemetry.Perf.Snapshot(extensions.Runtime.CollectExtraPerf()), "Perf unavailable.", cancellationToken),
            "/api/events" => BridgeSseStream.StreamAsync(
                stream, graph, telemetry, request.HasQueryFlag("ended"), request.HasQueryFlag("services"),
                request.HasQueryFlag("logs"), cancellationToken),
            _ => BridgeHttp.WriteJsonAsync(
                stream, 404, "Not Found", new { error = $"Unknown route '{request.Path}'." }, cancellationToken),
        };

    private BridgeScopeSections? InspectScopeSections(long scopeId)
    {
        var node = BridgeEntInspector.FindScopeNode(graph, scopeId);

        if (node == null)
            return null;

        if (!graph.TryGetActiveScope(node.Id, out var scope))
            return new(scopeId, []);

        return new(scopeId, extensions.Runtime.CollectSections(scope));
    }

    private BridgeSectionData? InspectSectionDetail(long scopeId, string sectionName)
    {
        var node = BridgeEntInspector.FindScopeNode(graph, scopeId);

        if (node == null || !graph.TryGetActiveScope(node.Id, out var scope))
            return null;

        return extensions.Runtime.TryInspectSection(scope, scopeId, sectionName, out var data) ? data : null;
    }

    private Task WriteScopeServicesAsync(Stream stream, long scopeId, CancellationToken cancellationToken)
    {
        var services = BridgeServiceInspector.InspectScope(graph, scopeId);

        if (services == null)
            return BridgeHttp.WriteJsonAsync(stream, 404, "Not Found", new { error = $"Unknown scope id '{scopeId}'." }, cancellationToken);

        return BridgeHttp.WriteJsonAsync(stream, 200, "OK", services, cancellationToken);
    }

    private async Task WriteFrameInspectedAsync<T>(
        Stream stream,
        Func<T?> inspect,
        string notFoundMessage,
        CancellationToken cancellationToken) where T : class
    {
        T? payload;

        try
        {
            payload = framePump != null ? await framePump.InvokeAsync(inspect, cancellationToken) : inspect();
        }
        catch (TimeoutException exception)
        {
            await BridgeHttp.WriteJsonAsync(stream, 503, "Service Unavailable", new { error = exception.Message }, cancellationToken);
            return;
        }

        if (payload == null)
            await BridgeHttp.WriteJsonAsync(stream, 404, "Not Found", new { error = notFoundMessage }, cancellationToken);
        else await BridgeHttp.WriteJsonAsync(stream, 200, "OK", payload, cancellationToken);
    }

    private async Task WriteFrameCaptureAsync(
        Stream stream,
        long scopeId,
        BridgeHttpRequest request,
        CancellationToken cancellationToken)
    {
        if (BridgeEntInspector.FindScopeNode(graph, scopeId) == null)
        {
            await BridgeHttp.WriteJsonAsync(stream, 404, "Not Found", new { error = $"Unknown scope id '{scopeId}'." }, cancellationToken);
            return;
        }

        if (!extensions.HasFrameCapture)
        {
            await BridgeHttp.WriteJsonAsync(
                stream, 404, "Not Found", new { error = "Framebuffer capture is not available for this host." }, cancellationToken);
            return;
        }

        var rawWidth = request.GetQueryInt64("maxWidth");
        var maxWidth = rawWidth <= 0 ? DefaultFrameWidth : (int)Math.Clamp(rawWidth, MinFrameWidth, MaxFrameWidth);
        BridgeCapturedImage? captured = null;

        try
        {
            Func<BridgeCapturedImage?> work = () => extensions.TryCaptureFrame(maxWidth, out var image) ? image : null;
            var attempts = framePump != null ? MaxFrameWarmupAttempts : 1;

            for (var i = 0; i < attempts; i++)
            {
                captured = framePump != null ? await framePump.InvokeAsync(work, cancellationToken) : work();

                if (captured.HasValue)
                    break;
            }
        }
        catch (TimeoutException exception)
        {
            await BridgeHttp.WriteJsonAsync(stream, 503, "Service Unavailable", new { error = exception.Message }, cancellationToken);
            return;
        }

        if (!captured.HasValue)
        {
            await BridgeHttp.WriteJsonAsync(stream, 204, "No Content", new { status = "warming_up" }, cancellationToken);
            return;
        }

        await BridgeHttp.WriteResponseAsync(
            stream, 200, "OK", captured.Value.ContentType, captured.Value.Bytes, null, cancellationToken);
    }
}
