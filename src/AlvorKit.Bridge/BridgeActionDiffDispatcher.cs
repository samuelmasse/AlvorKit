namespace AlvorKit;

/// <summary>Handles authenticated dev action invocation, baseline snapshots, and state diff endpoints.</summary>
internal static class BridgeActionDiffDispatcher
{
    /// <summary>Executes <c>POST /api/actions/{name}</c> on the frame thread.</summary>
    internal static async Task HandleActionAsync(
        Stream stream,
        BridgeHttpRequest request,
        BridgeExtensions extensions,
        BridgeFramePump? framePump,
        string actionName,
        CancellationToken cancellationToken)
    {
        if (!request.TryParseJson(out var doc, out var parseError))
        {
            await BridgeHttp.WriteJsonAsync(stream, 400, "Bad Request", new { error = parseError }, cancellationToken);
            return;
        }

        using var fallbackDoc = doc == null ? JsonDocument.Parse("{}") : null;
        using var ownedDoc = doc;
        var root = (ownedDoc ?? fallbackDoc!).RootElement;
        var args = root.ValueKind == JsonValueKind.Object
            && root.TryGetProperty("args", out var nested) && nested.ValueKind == JsonValueKind.Object
            ? nested.Clone()
            : root.Clone();

        var run = await BridgeMutationDispatcher.RunOnFrameAsync(
            framePump,
            () => extensions.Runtime.TryInvokeAction(actionName, args, out var result) ? result : null,
            cancellationToken);

        if (run.TimedOut)
            await BridgeHttp.WriteJsonAsync(stream, 503, "Service Unavailable", new { error = run.TimeoutError }, cancellationToken);
        else if (run.Value == null)
            await BridgeHttp.WriteJsonAsync(stream, 404, "Not Found", new { error = $"Unknown action '{actionName}'." }, cancellationToken);
        else if (run.Value.Ok)
            await BridgeHttp.WriteJsonAsync(stream, 200, "OK", run.Value, cancellationToken);
        else
            await BridgeHttp.WriteJsonAsync(stream, 400, "Bad Request", run.Value, cancellationToken);
    }

    /// <summary>Executes <c>POST /api/scopes/{id}/snapshots</c> on the frame thread.</summary>
    internal static async Task HandleSnapshotAsync(
        Stream stream,
        BridgeHttpRequest request,
        InjectorScopeGraph graph,
        BridgeTelemetry telemetry,
        BridgeExtensions extensions,
        BridgeFramePump? framePump,
        long scopeId,
        CancellationToken cancellationToken)
    {
        if (!request.TryParseJson(out var doc, out var parseError))
        {
            await BridgeHttp.WriteJsonAsync(stream, 400, "Bad Request", new { error = parseError }, cancellationToken);
            return;
        }

        string? entId = null;

        using (doc)
        {
            if (doc != null && doc.RootElement.ValueKind == JsonValueKind.Object
                && doc.RootElement.TryGetProperty("entId", out var prop) && prop.ValueKind == JsonValueKind.String)
            {
                entId = prop.GetString();
            }
        }

        var run = await BridgeMutationDispatcher.RunOnFrameAsync(
            framePump,
            () => telemetry.Diffs.Capture(graph, telemetry.EntTable, extensions, scopeId, entId),
            cancellationToken);

        if (run.TimedOut)
            await BridgeHttp.WriteJsonAsync(stream, 503, "Service Unavailable", new { error = run.TimeoutError }, cancellationToken);
        else if (run.Value == null)
        {
            await BridgeHttp.WriteJsonAsync(
                stream, 404, "Not Found", new { error = $"Unknown or ended scope '{scopeId}'." }, cancellationToken);
        }
        else
            await BridgeHttp.WriteJsonAsync(stream, 200, "OK", run.Value, cancellationToken);
    }

    /// <summary>Executes <c>POST /api/scopes/{id}/diff</c> on the frame thread.</summary>
    internal static async Task HandleDiffAsync(
        Stream stream,
        BridgeHttpRequest request,
        InjectorScopeGraph graph,
        BridgeTelemetry telemetry,
        BridgeExtensions extensions,
        BridgeFramePump? framePump,
        long scopeId,
        CancellationToken cancellationToken)
    {
        if (!request.TryParseJson(out var doc, out var parseError))
        {
            await BridgeHttp.WriteJsonAsync(stream, 400, "Bad Request", new { error = parseError }, cancellationToken);
            return;
        }

        string? snapshotId = null;

        using (doc)
        {
            if (doc != null && doc.RootElement.ValueKind == JsonValueKind.Object
                && doc.RootElement.TryGetProperty("snapshotId", out var prop) && prop.ValueKind == JsonValueKind.String)
            {
                snapshotId = prop.GetString();
            }
        }

        var run = await BridgeMutationDispatcher.RunOnFrameAsync(
            framePump,
            () => telemetry.Diffs.Diff(graph, telemetry.EntTable, extensions, scopeId, snapshotId),
            cancellationToken);

        if (run.TimedOut)
            await BridgeHttp.WriteJsonAsync(stream, 503, "Service Unavailable", new { error = run.TimeoutError }, cancellationToken);
        else if (run.Value == null)
            await BridgeHttp.WriteJsonAsync(
                stream, 404, "Not Found", new { error = "No matching baseline snapshot found for this scope." }, cancellationToken);
        else
            await BridgeHttp.WriteJsonAsync(stream, 200, "OK", run.Value, cancellationToken);
    }
}
