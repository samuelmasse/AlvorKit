namespace AlvorKit;

/// <summary>Dispatches authenticated loopback HTTP/1.1 GET, POST, and SSE routes for <see cref="WorkbenchServer"/>.</summary>
/// <param name="backend">Target workbench host backend.</param>
/// <param name="events">Live SSE event fan-out hub.</param>
/// <param name="history">Retained frame and verify contact-sheet history.</param>
/// <param name="manifest">Active daemon session manifest.</param>
/// <param name="startedTicks">High-resolution start timestamp used to compute uptime.</param>
internal class WorkbenchServerRouter(
    IWorkbenchBackend backend,
    WorkbenchEventHub events,
    WorkbenchFrameHistory history,
    WorkbenchManifest manifest,
    long startedTicks)
{
    private const int SsePingIntervalMs = 15_000;
    private const int SseWaitSliceMs = 1_000;
    private const string HistoryPrefix = "/api/history/";
    private const string VerifyPrefix = "/api/verify/";
    private const string ContactSheetSuffix = "/contact-sheet.png";

    /// <summary>Routes one validated <c>GET</c> request.</summary>
    internal async Task RouteGetAsync(Stream stream, WorkbenchHttpRequest request, CancellationToken ct)
    {
        var path = request.Path;

        if (path == "/api/status")
        {
            var snap = backend.GetStatus();
            var uptime = Stopwatch.GetElapsedTime(startedTicks).TotalSeconds;
            var payload = new WorkbenchStatusPayload(
                manifest.SessionId, manifest.Name, manifest.RepoRoot,
                snap.Story, snap.Story, snap.Viewport,
                snap.ErrorCount, snap.WarningCount, snap.Generation,
                snap.WindowVisible, uptime, manifest.BaseFingerprint, snap.Audit);
            await WorkbenchHttp.WriteJsonAsync(stream, 200, "OK", payload, ct);
            return;
        }

        if (path == "/api/audit")
        {
            var audit = backend.GetLatestAudit();

            if (audit == null)
                await WorkbenchHttp.WriteJsonAsync(stream, 200, "OK", new BridgeUiAuditReport("", "", 0, 0, 0, []), ct);
            else await WorkbenchHttp.WriteJsonAsync(stream, 200, "OK", audit, ct);

            return;
        }

        if (path == "/api/stories")
        {
            await WorkbenchHttp.WriteJsonAsync(stream, 200, "OK", new { stories = backend.GetStories() }, ct);
            return;
        }

        if (path == "/api/events")
        {
            await StreamEventsAsync(stream, ct);
            return;
        }

        if (path == "/api/frame.png")
        {
            var png = backend.GetLatestFramePng();

            if (png == null && history.TryGetLatestFrame(out var cached))
                png = cached;

            if (png == null)
                await WorkbenchHttp.WriteJsonAsync(stream, 404, "Not Found", new { error = "No frame captured yet." }, ct);
            else await WorkbenchHttp.WriteResponseAsync(stream, 200, "OK", "image/png", png, ct);

            return;
        }

        if (path == "/api/history")
        {
            await WorkbenchHttp.WriteJsonAsync(stream, 200, "OK", new { frames = history.ListFrames() }, ct);
            return;
        }

        if (path.StartsWith(HistoryPrefix, StringComparison.Ordinal) && path.EndsWith(".png", StringComparison.Ordinal))
        {
            var frameId = Uri.UnescapeDataString(path[HistoryPrefix.Length..^4]);

            if (history.TryGetFrame(frameId, out var png))
                await WorkbenchHttp.WriteResponseAsync(stream, 200, "OK", "image/png", png, ct);
            else await WorkbenchHttp.WriteJsonAsync(stream, 404, "Not Found", new { error = $"Unknown frame '{frameId}'." }, ct);

            return;
        }

        if (path.StartsWith(VerifyPrefix, StringComparison.Ordinal)
            && path.EndsWith(ContactSheetSuffix, StringComparison.Ordinal))
        {
            var runId = Uri.UnescapeDataString(path[VerifyPrefix.Length..^ContactSheetSuffix.Length]);

            if (history.TryGetContactSheet(runId, out var png))
                await WorkbenchHttp.WriteResponseAsync(stream, 200, "OK", "image/png", png, ct);
            else await WorkbenchHttp.WriteJsonAsync(stream, 404, "Not Found", new { error = $"Unknown verify run '{runId}'." }, ct);

            return;
        }

        await WorkbenchHttp.WriteJsonAsync(stream, 404, "Not Found", new { error = $"Unknown route '{path}'." }, ct);
    }

    /// <summary>Routes one token-authenticated <c>POST</c> request.</summary>
    internal async Task RoutePostAsync(Stream stream, WorkbenchHttpRequest request, CancellationToken ct)
    {
        var path = request.Path;

        if (path == "/api/mount")
        {
            if (!request.TryDeserializeJson<WorkbenchMountRequest>(out var req, out var err))
            {
                await WorkbenchHttp.WriteJsonAsync(stream, 400, "Bad Request", new { ok = false, error = err }, ct);
                return;
            }

            if (req == null || string.IsNullOrWhiteSpace(req.Story))
            {
                var errObj = new { ok = false, error = "Field 'story' is required." };
                await WorkbenchHttp.WriteJsonAsync(stream, 400, "Bad Request", errObj, ct);
                return;
            }

            var result = backend.Mount(req.Story, req.Viewport);
            await WorkbenchHttp.WriteJsonAsync(stream, result.Ok ? 200 : 404, result.Ok ? "OK" : "Not Found", result, ct);
            return;
        }

        if (path == "/api/reload")
        {
            if (!request.TryDeserializeJson<WorkbenchReloadRequest>(out var req, out var err))
            {
                await WorkbenchHttp.WriteJsonAsync(stream, 400, "Bad Request", new { ok = false, error = err }, ct);
                return;
            }

            var result = backend.Reload(req?.Projects);
            var status = result.Ok ? 200 : 422;
            var reason = result.Ok ? "OK" : "Unprocessable Content";
            await WorkbenchHttp.WriteJsonAsync(stream, status, reason, result, ct);
            return;
        }

        if (path == "/api/verify")
        {
            if (!request.TryDeserializeJson<WorkbenchVerifyRequest>(out var req, out var err))
            {
                await WorkbenchHttp.WriteJsonAsync(stream, 400, "Bad Request", new { ok = false, error = err }, ct);
                return;
            }

            var result = backend.Verify(req ?? new(null, null, null, null, null, null));
            await WorkbenchHttp.WriteJsonAsync(stream, 200, "OK", result, ct);
            return;
        }

        if (path == "/api/gallery")
        {
            if (!request.TryDeserializeJson<WorkbenchGalleryRequest>(out var req, out var err))
            {
                await WorkbenchHttp.WriteJsonAsync(stream, 400, "Bad Request", new { ok = false, error = err }, ct);
                return;
            }

            var result = backend.RunGallery(req?.Viewports, req?.OutDir);
            await WorkbenchHttp.WriteJsonAsync(stream, 200, "OK", result, ct);
            return;
        }

        if (path == "/api/interact")
        {
            if (!request.TryDeserializeJson<WorkbenchInteractRequest>(out var req, out var err) || req == null)
            {
                await WorkbenchHttp.WriteJsonAsync(stream, 400, "Bad Request", new { ok = false, error = err ?? "Body required." }, ct);
                return;
            }

            var result = backend.Interact(req);
            await WorkbenchHttp.WriteJsonAsync(stream, result.Ok ? 200 : 400, result.Ok ? "OK" : "Bad Request", result, ct);
            return;
        }

        if (path == "/api/window/show")
        {
            var visible = backend.SetWindowVisible(true);
            await WorkbenchHttp.WriteJsonAsync(stream, 200, "OK", new { ok = true, windowVisible = visible }, ct);
            return;
        }

        if (path == "/api/window/hide")
        {
            var visible = backend.SetWindowVisible(false);
            await WorkbenchHttp.WriteJsonAsync(stream, 200, "OK", new { ok = true, windowVisible = visible }, ct);
            return;
        }

        if (path == "/api/shutdown")
        {
            await WorkbenchHttp.WriteJsonAsync(stream, 200, "OK", new { ok = true, stopping = true }, ct);
            backend.RequestShutdown();
            return;
        }

        await WorkbenchHttp.WriteJsonAsync(stream, 404, "Not Found", new { ok = false, error = $"Unknown route '{path}'." }, ct);
    }

    private async Task StreamEventsAsync(Stream stream, CancellationToken ct)
    {
        await WorkbenchHttp.WriteSseHeadersAsync(stream, ct);
        var seenSeq = events.LatestSequence;

        var audit = backend.GetLatestAudit();

        if (audit != null)
            await WorkbenchHttp.WriteSseRawEventAsync(stream, "audit", JsonSerializer.Serialize(audit, WorkbenchJson.Compact), ct);

        var lastWriteTicks = Stopwatch.GetTimestamp();

        while (!ct.IsCancellationRequested)
        {
            var waitTask = events.WaitNextAsync(seenSeq);

            try
            {
                await waitTask.WaitAsync(TimeSpan.FromMilliseconds(SseWaitSliceMs), ct);
            }
            catch (TimeoutException)
            {
            }

            var (latestSeq, batch) = events.SnapshotSince(seenSeq);

            if (latestSeq > seenSeq)
            {
                seenSeq = latestSeq;

                for (var i = 0; i < batch.Length; i++)
                    await WorkbenchHttp.WriteSseRawEventAsync(stream, batch[i].EventName, batch[i].JsonPayload, ct);

                lastWriteTicks = Stopwatch.GetTimestamp();
            }
            else if (Stopwatch.GetElapsedTime(lastWriteTicks).TotalMilliseconds >= SsePingIntervalMs)
            {
                await WorkbenchHttp.WriteSsePingAsync(stream, ct);
                lastWriteTicks = Stopwatch.GetTimestamp();
            }
        }
    }
}
