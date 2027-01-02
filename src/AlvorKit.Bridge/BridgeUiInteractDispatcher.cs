namespace AlvorKit;

/// <summary>Handles token-authenticated semantic UI interaction requests (<c>POST /api/scopes/{id}/ui/interact</c>).</summary>
internal static class BridgeUiInteractDispatcher
{
    /// <summary>Parses a UI interact request, locates the target node on the frame thread, and drives input if available.</summary>
    internal static async Task HandleAsync(
        Stream stream,
        BridgeHttpRequest request,
        InjectorScopeGraph graph,
        BridgeTelemetry telemetry,
        BridgeExtensions extensions,
        BridgeFramePump? framePump,
        long scopeId,
        CancellationToken cancellationToken)
    {
        if (!TryParseRequest(request, out var interact, out var parseError) || interact == null)
        {
            await BridgeHttp.WriteJsonAsync(
                stream, 400, "Bad Request", new { error = parseError ?? "Invalid UI interact request body." }, cancellationToken);
            return;
        }

        var run = await BridgeMutationDispatcher.RunOnFrameAsync(
            framePump,
            () => Execute(graph, telemetry, extensions, scopeId, interact),
            cancellationToken);

        if (run.TimedOut)
        {
            await BridgeHttp.WriteJsonAsync(stream, 503, "Service Unavailable", new { error = run.TimeoutError }, cancellationToken);
            return;
        }

        var outcome = run.Value;

        if (outcome.StatusCode == 200 && outcome.Result != null)
        {
            await BridgeHttp.WriteJsonAsync(stream, 200, "OK", outcome.Result, cancellationToken);
            return;
        }

        var reason = outcome.StatusCode == 404 ? "Not Found" : "Bad Request";
        await BridgeHttp.WriteJsonAsync(stream, outcome.StatusCode, reason, new { error = outcome.Error }, cancellationToken);
    }

    private static bool TryParseRequest(
        BridgeHttpRequest request,
        out BridgeUiInteractRequest? parsed,
        out string? error)
    {
        parsed = null;
        error = null;

        if (!request.TryParseJson(out var doc, out error) || doc == null || doc.RootElement.ValueKind != JsonValueKind.Object)
        {
            error ??= "Expected a JSON object body.";
            return false;
        }

        using (doc)
        {
            var root = doc.RootElement;
            var action = root.TryGetProperty("action", out var actionProp) && actionProp.ValueKind == JsonValueKind.String
                ? actionProp.GetString() ?? ""
                : "";

            if (action is not ("click-text" or "hover-text" or "click-id"))
            {
                error = "Field 'action' must be 'click-text', 'hover-text', or 'click-id'.";
                return false;
            }

            var text = root.TryGetProperty("text", out var textProp) && textProp.ValueKind == JsonValueKind.String
                ? textProp.GetString()
                : null;
            var key = root.TryGetProperty("key", out var keyProp) && keyProp.ValueKind == JsonValueKind.String
                ? keyProp.GetString()
                : null;
            var exact = root.TryGetProperty("exact", out var exactProp) && exactProp.ValueKind == JsonValueKind.True;
            var index = 0;

            if (root.TryGetProperty("index", out var indexProp))
            {
                if (indexProp.ValueKind != JsonValueKind.Number || !indexProp.TryGetInt32(out index) || index < 0)
                {
                    error = "Field 'index' must be a non-negative integer.";
                    return false;
                }
            }

            if (action is "click-text" or "hover-text" && string.IsNullOrWhiteSpace(text))
            {
                error = $"Action '{action}' requires a non-empty 'text' field.";
                return false;
            }

            if (action == "click-id" && string.IsNullOrWhiteSpace(key))
            {
                error = "Action 'click-id' requires a non-empty 'key' field.";
                return false;
            }

            parsed = new(action, text, key, exact, index);
            return true;
        }
    }

    private static InteractOutcome Execute(
        InjectorScopeGraph graph,
        BridgeTelemetry telemetry,
        BridgeExtensions extensions,
        long scopeId,
        BridgeUiInteractRequest interact)
    {
        var graphSnapshot = graph.Snapshot(true);
        var current = FindNode(graphSnapshot.Nodes, scopeId);

        if (current == null)
            return new(404, null, $"Unknown scope id '{scopeId}'.");

        BridgeUiCapture capture = default;
        long uiScopeId = 0;
        var foundUi = false;

        while (current != null)
        {
            if (graph.TryGetActiveScope(current.Id, out var scope) && extensions.TryCaptureUi(scope, out capture))
            {
                uiScopeId = current.Id.Value;
                foundUi = true;
                break;
            }

            current = current.ParentId is { } parentId ? FindNode(graphSnapshot.Nodes, parentId.Value) : null;
        }

        if (!foundUi)
            return new(404, null, $"No active UI runtime found for scope '{scopeId}'.");

        var located = interact.Action == "click-id"
            ? BridgeUiLocator.TryFindByKey(capture, interact.Key!, out var match)
            : BridgeUiLocator.TryFindByText(capture, interact.Text!, interact.Exact, interact.Index, out match);

        if (!located)
        {
            var desc = interact.Action == "click-id"
                ? $"key '{interact.Key}'"
                : $"text '{interact.Text}' (index {interact.Index})";
            return new(404, null, $"No visible UI node matched {desc}.");
        }

        var surface = capture.Surfaces[match.SurfaceIndex];
        var entId = telemetry.EntTable.GetOrAssignId(
            uiScopeId, match.Node.Ent, surface.ArenaName, surface.ArenaType, match.Node.Label, match.Node.Kind);
        var center = match.ScreenCenter;
        var executed = false;

        if (extensions.TryGetUiInputDriver(out var driver))
        {
            var ok = interact.Action == "hover-text"
                ? driver.TryHover(center, out var driverError)
                : driver.TryClick(center, out driverError);

            if (!ok)
                return new(400, null, driverError ?? $"UI input driver rejected '{interact.Action}'.");

            executed = true;
            var target = interact.Action == "click-id" ? interact.Key : interact.Text;
            telemetry.LiveEvents.Record(
                "interaction",
                new BridgeInteractionEvent(
                    interact.Action, target, match.NodePath, match.Node.UiKey, center.X, center.Y, DateTimeOffset.UtcNow));
        }

        var sr = match.Node.ScreenRect;
        var result = new BridgeUiInteractResult(
            interact.Action,
            executed,
            entId,
            match.NodePath,
            match.Node.UiKey,
            [center.X, center.Y],
            [sr.Min.X, sr.Min.Y, sr.Size.X, sr.Size.Y]);
        return new(200, result, null);
    }

    private static InjectorScopeGraphNodeSnapshot? FindNode(InjectorScopeGraphNodeSnapshot[] nodes, long scopeId)
    {
        for (var i = 0; i < nodes.Length; i++)
        {
            if (nodes[i].Id.Value == scopeId)
                return nodes[i];
        }

        return null;
    }

    private readonly record struct InteractOutcome(int StatusCode, BridgeUiInteractResult? Result, string? Error);
}
