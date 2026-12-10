namespace AlvorKit;

/// <summary>Dispatches authenticated Bridge eval (<c>POST /api/scopes/{id}/eval</c>) and hot-patch (<c>POST /api/patch</c>).</summary>
internal static class BridgeEvalPatchDispatcher
{
    /// <summary>Validates and executes a compiled <see cref="IBridgeEvalCommand"/> on the frame pump or frozen-inspection lane.</summary>
    internal static async Task HandleEvalAsync(
        Stream stream,
        BridgeHttpRequest request,
        InjectorScopeGraph graph,
        BridgeTelemetry telemetry,
        BridgeFramePump? framePump,
        long scopeId,
        CancellationToken cancellationToken)
    {
        BridgeEvalRequest? evalRequest;

        try
        {
            evalRequest = JsonSerializer.Deserialize<BridgeEvalRequest>(request.Body, BridgeJson.Compact);
        }
        catch (JsonException exception)
        {
            await BridgeHttp.WriteJsonAsync(
                stream, 400, "Bad Request", new { error = $"Invalid JSON body: {exception.Message}" }, cancellationToken);
            return;
        }

        if (evalRequest == null || string.IsNullOrWhiteSpace(evalRequest.EntryType) || evalRequest.Assembly is not { Length: > 0 })
        {
            await BridgeHttp.WriteJsonAsync(
                stream, 400, "Bad Request", new { error = "Body must include non-empty 'entryType' and 'assembly'." }, cancellationToken);
            return;
        }

        Func<BridgeEvalResult> work = () => BridgeEvalRunner.Run(
            graph, scopeId, evalRequest.EntryType, evalRequest.Assembly, evalRequest.Symbols, evalRequest.Frozen);

        BridgeEvalResult result;

        if (evalRequest.Frozen)
        {
            result = await telemetry.Code.Heartbeat.ExecuteFrozenAsync(scopeId, work, cancellationToken);
        }
        else
        {
            var run = await BridgeMutationDispatcher.RunOnFrameAsync(framePump, work, cancellationToken);

            if (run.TimedOut)
            {
                await BridgeHttp.WriteJsonAsync(stream, 503, "Service Unavailable", new { error = run.TimeoutError }, cancellationToken);
                return;
            }

            result = run.Value;
        }

        telemetry.ScopeLog.RecordDiagnostic("Eval", result.Status, scopeId, evalRequest.EntryType, result.ElapsedMs, graph.Revision);
        await BridgeHttp.WriteJsonAsync(stream, 200, "OK", result, cancellationToken);
    }

    /// <summary>Validates and applies a single-method EnC hot-patch delta on the frame pump.</summary>
    internal static async Task HandlePatchAsync(
        Stream stream,
        BridgeHttpRequest request,
        InjectorScopeGraph graph,
        BridgeTelemetry telemetry,
        BridgeFramePump? framePump,
        CancellationToken cancellationToken)
    {
        if (!telemetry.Code.TryGetPatchLedger(out var ledger, out var disabledReason) || ledger == null)
        {
            await BridgeHttp.WriteJsonAsync(
                stream, 409, "Conflict", new { error = disabledReason ?? "Hot Patch is disabled for this process." }, cancellationToken);
            return;
        }

        BridgePatchApplyRequest? patchRequest;

        try
        {
            patchRequest = JsonSerializer.Deserialize<BridgePatchApplyRequest>(request.Body, BridgeJson.Compact);
        }
        catch (JsonException exception)
        {
            await BridgeHttp.WriteJsonAsync(
                stream, 400, "Bad Request", new { error = $"Invalid JSON body: {exception.Message}" }, cancellationToken);
            return;
        }

        if (patchRequest == null)
        {
            await BridgeHttp.WriteJsonAsync(
                stream, 400, "Bad Request", new { error = "Hot-patch request body is required." }, cancellationToken);
            return;
        }

        var timer = Stopwatch.StartNew();
        var run = await BridgeMutationDispatcher.RunOnFrameAsync(framePump, () => ledger.Apply(patchRequest), cancellationToken);
        timer.Stop();

        if (run.TimedOut)
        {
            await BridgeHttp.WriteJsonAsync(stream, 503, "Service Unavailable", new { error = run.TimeoutError }, cancellationToken);
            return;
        }

        var result = run.Value;
        var label = patchRequest.MethodName ?? patchRequest.SourceFile ?? patchRequest.UpdateId;
        var elapsedMs = Math.Round(timer.Elapsed.TotalMilliseconds, 3);
        telemetry.ScopeLog.RecordDiagnostic("Patch", result.Status, 0, label, elapsedMs, graph.Revision);
        await BridgeHttp.WriteJsonAsync(stream, 200, "OK", result, cancellationToken);
    }
}
