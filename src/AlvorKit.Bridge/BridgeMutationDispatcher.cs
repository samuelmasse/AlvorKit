namespace AlvorKit;

/// <summary>Dispatches token-authenticated mutating HTTP requests (<c>POST</c>, <c>PATCH</c>, <c>DELETE</c>).</summary>
internal static class BridgeMutationDispatcher
{
    private const int MaxStepTicks = 600;

    /// <summary>Outcome of executing a synchronous inspection or mutation delegate on <see cref="BridgeFramePump"/>.</summary>
    internal readonly record struct FrameOutcome<T>(T Value, bool TimedOut, string? TimeoutError);

    /// <summary>Routes one authenticated mutation request and writes its JSON response.</summary>
    internal static Task RouteAsync(
        Stream stream,
        BridgeHttpRequest request,
        InjectorScopeGraph graph,
        BridgeTelemetry telemetry,
        BridgeExtensions extensions,
        BridgeFramePump? framePump,
        CancellationToken cancellationToken)
    {
        if (request.Method.Equals("DELETE", StringComparison.Ordinal)
            && BridgeRouter.TryParseScopeEntDetail(request.Path, out var deleteScopeId, out var deleteEntId))
        {
            return HandleDeleteEntAsync(stream, graph, telemetry, framePump, deleteScopeId, deleteEntId, cancellationToken);
        }

        if (request.Method.Equals("POST", StringComparison.Ordinal) || request.Method.Equals("PATCH", StringComparison.Ordinal))
        {
            if (BridgeRouter.TryParseScopeEntComponent(request.Path, out var scopeId, out var entId, out var compName))
            {
                return HandleMutateComponentAsync(
                    stream, request, graph, telemetry, extensions, framePump, scopeId, entId, compName, cancellationToken);
            }

            if (request.Path.Equals("/api/clock", StringComparison.Ordinal))
                return HandleClockAsync(stream, request, extensions, framePump, cancellationToken);

            if (BridgeRouter.TryParseAction(request.Path, out var actionName))
                return BridgeActionDiffDispatcher.HandleActionAsync(stream, request, extensions, framePump, actionName, cancellationToken);

            if (BridgeRouter.TryParseScopeSnapshots(request.Path, out var snapScopeId))
                return BridgeActionDiffDispatcher.HandleSnapshotAsync(
                    stream, request, graph, telemetry, extensions, framePump, snapScopeId, cancellationToken);

            if (BridgeRouter.TryParseScopeDiff(request.Path, out var diffScopeId))
                return BridgeActionDiffDispatcher.HandleDiffAsync(
                    stream, request, graph, telemetry, extensions, framePump, diffScopeId, cancellationToken);

            if (BridgeRouter.TryParseScopeEval(request.Path, out var evalScopeId))
                return BridgeEvalPatchDispatcher.HandleEvalAsync(
                    stream, request, graph, telemetry, framePump, evalScopeId, cancellationToken);

            if (BridgeRouter.TryParseScopeUiInteract(request.Path, out var uiInteractScopeId))
            {
                return BridgeUiInteractDispatcher.HandleAsync(
                    stream, request, graph, telemetry, extensions, framePump, uiInteractScopeId, cancellationToken);
            }

            if (request.Path.Equals("/api/patch", StringComparison.Ordinal))
                return BridgeEvalPatchDispatcher.HandlePatchAsync(
                    stream, request, graph, telemetry, framePump, cancellationToken);
        }

        return BridgeHttp.WriteJsonAsync(
            stream, 404, "Not Found", new { error = $"Unknown mutation route '{request.Method} {request.Path}'." }, cancellationToken);
    }

    /// <summary>Executes <paramref name="work"/> on <paramref name="framePump"/> when present, catching frame timeouts.</summary>
    internal static async Task<FrameOutcome<T>> RunOnFrameAsync<T>(
        BridgeFramePump? framePump,
        Func<T> work,
        CancellationToken cancellationToken)
    {
        try
        {
            var value = framePump != null ? await framePump.InvokeAsync(work, cancellationToken) : work();
            return new(value, false, null);
        }
        catch (TimeoutException exception)
        {
            return new(default!, true, exception.Message);
        }
    }

    private static async Task HandleMutateComponentAsync(
        Stream stream,
        BridgeHttpRequest request,
        InjectorScopeGraph graph,
        BridgeTelemetry telemetry,
        BridgeExtensions extensions,
        BridgeFramePump? framePump,
        long scopeId,
        string entId,
        string componentName,
        CancellationToken cancellationToken)
    {
        if (!request.TryParseJson(out var doc, out var parseError) || doc == null)
        {
            await BridgeHttp.WriteJsonAsync(
                stream, 400, "Bad Request", new { error = parseError ?? "JSON object body required." }, cancellationToken);
            return;
        }

        using (doc)
        {
            var root = doc.RootElement;

            if (root.ValueKind != JsonValueKind.Object)
            {
                await BridgeHttp.WriteJsonAsync(
                    stream, 400, "Bad Request", new { error = "Expected a JSON object body." }, cancellationToken);
                return;
            }

            var unset = root.TryGetProperty("unset", out var unsetProp) && unsetProp.ValueKind == JsonValueKind.True;
            var hasValue = root.TryGetProperty("value", out var valueProp);

            if (!unset && !hasValue)
            {
                await BridgeHttp.WriteJsonAsync(
                    stream, 400, "Bad Request", new { error = "Body must include 'value' or 'unset': true." }, cancellationToken);
                return;
            }

            var cloned = hasValue ? valueProp.Clone() : default;
            var result = await RunOnFrameAsync(
                framePump,
                () => BridgeEntMutationEngine.MutateComponent(
                    graph, telemetry.EntTable, extensions, scopeId, entId, componentName, unset, cloned),
                cancellationToken);

            if (result.TimedOut)
            {
                await BridgeHttp.WriteJsonAsync(stream, 503, "Service Unavailable", new { error = result.TimeoutError }, cancellationToken);
                return;
            }

            var outcome = result.Value;

            if (outcome.StatusCode == 200 && outcome.Detail != null)
                await BridgeHttp.WriteJsonAsync(stream, 200, "OK", outcome.Detail, cancellationToken);
            else
                await WriteStatusErrorAsync(stream, outcome.StatusCode, outcome.Error ?? "Mutation failed.", cancellationToken);
        }
    }

    private static async Task HandleDeleteEntAsync(
        Stream stream,
        InjectorScopeGraph graph,
        BridgeTelemetry telemetry,
        BridgeFramePump? framePump,
        long scopeId,
        string entId,
        CancellationToken cancellationToken)
    {
        var result = await RunOnFrameAsync(
            framePump,
            () => BridgeEntMutationEngine.DisposeEnt(graph, telemetry.EntTable, scopeId, entId),
            cancellationToken);

        if (result.TimedOut)
        {
            await BridgeHttp.WriteJsonAsync(stream, 503, "Service Unavailable", new { error = result.TimeoutError }, cancellationToken);
            return;
        }

        var outcome = result.Value;

        if (outcome.StatusCode == 200)
            await BridgeHttp.WriteJsonAsync(stream, 200, "OK", new { deleted = true, scopeId, entId }, cancellationToken);
        else
            await WriteStatusErrorAsync(stream, outcome.StatusCode, outcome.Error ?? "Failed to dispose Ent.", cancellationToken);
    }

    private static async Task HandleClockAsync(
        Stream stream,
        BridgeHttpRequest request,
        BridgeExtensions extensions,
        BridgeFramePump? framePump,
        CancellationToken cancellationToken)
    {
        if (!request.TryParseJson(out var doc, out var parseError) || doc == null || doc.RootElement.ValueKind != JsonValueKind.Object)
        {
            await BridgeHttp.WriteJsonAsync(
                stream, 400, "Bad Request", new { error = parseError ?? "JSON object body required." }, cancellationToken);
            return;
        }

        using (doc)
        {
            var root = doc.RootElement;
            bool? paused = null;
            float? timeScale = null;
            int? stepTicks = null;

            if (root.TryGetProperty("paused", out var p) && p.ValueKind is JsonValueKind.True or JsonValueKind.False)
                paused = p.GetBoolean();

            if (root.TryGetProperty("timeScale", out var ts))
            {
                if (ts.ValueKind != JsonValueKind.Number || !ts.TryGetSingle(out var scale) || !float.IsFinite(scale) || scale <= 0f)
                {
                    await BridgeHttp.WriteJsonAsync(
                        stream, 400, "Bad Request", new { error = "timeScale must be a positive finite number." }, cancellationToken);
                    return;
                }

                timeScale = scale;
            }

            if (root.TryGetProperty("stepTicks", out var st))
            {
                if (st.ValueKind != JsonValueKind.Number || !st.TryGetInt32(out var ticks) || ticks < 0 || ticks > MaxStepTicks)
                {
                    var msg = $"stepTicks must be an integer between 0 and {MaxStepTicks}.";
                    await BridgeHttp.WriteJsonAsync(stream, 400, "Bad Request", new { error = msg }, cancellationToken);
                    return;
                }

                stepTicks = ticks;
            }

            var command = new BridgeClockCommand(paused, timeScale, stepTicks);
            var run = await RunOnFrameAsync(framePump, () => extensions.Runtime.ApplyClock(command), cancellationToken);

            if (run.TimedOut)
            {
                await BridgeHttp.WriteJsonAsync(stream, 503, "Service Unavailable", new { error = run.TimeoutError }, cancellationToken);
            }
            else if (run.Value == null)
            {
                await BridgeHttp.WriteJsonAsync(
                    stream, 404, "Not Found", new { error = "Clock control is not registered on this host." }, cancellationToken);
            }
            else
            {
                await BridgeHttp.WriteJsonAsync(stream, 200, "OK", run.Value, cancellationToken);
            }
        }
    }

    private static Task WriteStatusErrorAsync(Stream stream, int statusCode, string error, CancellationToken cancellationToken) =>
        BridgeHttp.WriteJsonAsync(stream, statusCode, statusCode == 404 ? "Not Found" : "Bad Request", new { error }, cancellationToken);
}
