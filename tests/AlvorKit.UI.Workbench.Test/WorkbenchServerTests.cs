namespace AlvorKit;

/// <summary>Verifies <see cref="WorkbenchServer"/> HTTP routes, SSE streaming, token auth, history, and manifest cleanup.</summary>
[TestClass]
public class WorkbenchServerTests
{
    /// <summary>Tests status, audit, stories, history, contact-sheet, SSE events, 401 token auth, and manifest cleanup.</summary>
    [TestMethod]
    public async Task LoopbackServerServesRoutesStreamsSseEnforcesTokenAndCleansUpManifest()
    {
        using var workspace = TempWorkspace.Create("alvor-wb-server");
        var fakeProject = Path.Join(workspace.Root, "Demo.Stories.csproj");
        var backend = new FakeWorkbenchBackend();
        var options = new WorkbenchServerOptions(
            "DemoWorkbench",
            workspace.Root,
            fakeProject,
            "abc123fingerprint",
            0,
            1,
            workspace.Root);

        string manifestPath;

        using (var server = new WorkbenchServer(backend, options))
        {
            var manifest = server.Start();
            manifestPath = server.ManifestPath;
            Assert.IsTrue(File.Exists(manifestPath), "Manifest file should be created on Start.");
            Assert.AreEqual("DemoWorkbench", manifest.Name);
            Assert.AreEqual("abc123fingerprint", manifest.BaseFingerprint);

            var samplePng = BridgePngEncoder.EncodeRgba(new byte[4 * 4 * 4], 4, 4, 0).Bytes;
            var frameItem = server.PublishFrame("Gallery/Main", "1280x720@1.0", 1f, 4, 4, backend.GetLatestAudit(), samplePng);
            server.History.AddContactSheet("run-42", samplePng);

            using var http = new HttpClient { BaseAddress = new(manifest.Url) };

            // 1. GET /api/status
            var status = JsonSerializer.Deserialize<WorkbenchStatusPayload>(
                await http.GetStringAsync("/api/status"), WorkbenchJson.Compact);
            Assert.IsNotNull(status);
            Assert.AreEqual(manifest.SessionId, status.SessionId);
            Assert.AreEqual("Gallery/Main", status.Story);
            Assert.AreEqual("Gallery/Main", status.ActiveStory);
            Assert.AreEqual("abc123fingerprint", status.BaseFingerprint);

            // 2. GET /api/audit
            var audit = JsonSerializer.Deserialize<BridgeUiAuditReport>(
                await http.GetStringAsync("/api/audit"), WorkbenchJson.Compact);
            Assert.IsNotNull(audit);
            Assert.AreEqual("Gallery/Main", audit.Story);

            // 3. GET /api/stories
            var storiesJson = await http.GetStringAsync("/api/stories");
            StringAssert.Contains(storiesJson, "Gallery/Main");

            // 4. GET /api/history + /api/history/{id}.png + /api/frame.png + /api/verify/{runId}/contact-sheet.png
            var historyJson = await http.GetStringAsync("/api/history");
            StringAssert.Contains(historyJson, frameItem.FrameId);
            var latestPngRes = await http.GetAsync("/api/frame.png");
            Assert.AreEqual(HttpStatusCode.OK, latestPngRes.StatusCode);
            Assert.AreEqual("image/png", latestPngRes.Content.Headers.ContentType?.MediaType);

            var histPngRes = await http.GetAsync($"/api/history/{frameItem.FrameId}.png");
            Assert.AreEqual(HttpStatusCode.OK, histPngRes.StatusCode);

            var sheetRes = await http.GetAsync("/api/verify/run-42/contact-sheet.png");
            Assert.AreEqual(HttpStatusCode.OK, sheetRes.StatusCode);

            // 5. POST without X-Workbench-Token -> 401 Unauthorized
            using var unauthMount = await http.PostAsync(
                "/api/mount",
                new StringContent("{\"story\":\"Gallery/Main\"}", Encoding.UTF8, "application/json"));
            Assert.AreEqual(HttpStatusCode.Unauthorized, unauthMount.StatusCode);

            using var wrongToken = new HttpRequestMessage(HttpMethod.Post, "/api/reload");
            wrongToken.Headers.Add("X-Workbench-Token", "wrong-token");
            wrongToken.Content = new StringContent("{}", Encoding.UTF8, "application/json");
            using var wrongRes = await http.SendAsync(wrongToken);
            Assert.AreEqual(HttpStatusCode.Unauthorized, wrongRes.StatusCode);

            // 6. Authenticated POST routes succeed
            using var client = new WorkbenchDaemonClient(manifest);
            var mountRes = await client.PostAsync<WorkbenchMountRequest, WorkbenchMountResult>(
                "/api/mount", new("Gallery/Main", "1600x900@1"), CancellationToken.None);
            Assert.IsTrue(mountRes.Ok);

            var reloadRes = await client.PostAsync<WorkbenchReloadRequest, WorkbenchReloadResult>(
                "/api/reload", new(null), CancellationToken.None);
            Assert.IsTrue(reloadRes.Ok);
            Assert.AreEqual("CollectibleAlc", reloadRes.Tier);
            Assert.AreNotEqual(default, reloadRes.TimestampUtc);
            Assert.AreEqual(TimeSpan.Zero, reloadRes.TimestampUtc.Offset);

            var verifyRes = await client.PostAsync<WorkbenchVerifyRequest, WorkbenchVerifyResult>(
                "/api/verify", new(null, null, null, null, null, null), CancellationToken.None);
            Assert.IsTrue(verifyRes.Ok);
            Assert.AreNotEqual(default, verifyRes.TimestampUtc);
            Assert.AreEqual(TimeSpan.Zero, verifyRes.TimestampUtc.Offset);

            var (showStatus, _) = await client.PostRawAsync("/api/window/show", new { }, CancellationToken.None);
            Assert.AreEqual(HttpStatusCode.OK, showStatus);
            Assert.IsTrue(backend.IsWindowVisible);

            // 7. SSE /api/events receives initial audit + live frame & reload events
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            using var sseRes = await http.GetAsync("/api/events", HttpCompletionOption.ResponseHeadersRead, cts.Token);
            Assert.AreEqual(HttpStatusCode.OK, sseRes.StatusCode);
            await using var sseStream = await sseRes.Content.ReadAsStreamAsync(cts.Token);
            using var reader = new StreamReader(sseStream, Encoding.UTF8);

            var initialAuditEvent = await ReadSseEventAsync(reader, "audit", cts.Token);
            StringAssert.Contains(initialAuditEvent, "Gallery/Main");

            server.Events.Publish("reload", new WorkbenchReloadResult(
                true, "CollectibleAlc", "Demo.Stories", [], 12.5, 2, null, null, DateTimeOffset.UtcNow));
            server.Events.Publish("interaction", new WorkbenchInteractResult(
                true, "click-text", "Play", "Default/play", "play-btn", 100f, 50f, DateTimeOffset.UtcNow, null));

            var reloadEvent = await ReadSseEventAsync(reader, "reload", cts.Token);
            StringAssert.Contains(reloadEvent, "CollectibleAlc");

            var interactEvent = await ReadSseEventAsync(reader, "interaction", cts.Token);
            StringAssert.Contains(interactEvent, "play-btn");

            // 8. POST /api/shutdown sets shutdown flag
            var (shutStatus, _) = await client.PostRawAsync("/api/shutdown", new { }, CancellationToken.None);
            Assert.AreEqual(HttpStatusCode.OK, shutStatus);
            Assert.IsTrue(backend.ShutdownRequested);
        }

        Assert.IsFalse(File.Exists(manifestPath), "Manifest file should be removed when WorkbenchServer disposes.");
    }

    private static async Task<string> ReadSseEventAsync(StreamReader reader, string expectedEvent, CancellationToken ct)
    {
        string? eventName = null;
        string? data = null;

        while (true)
        {
            var line = await reader.ReadLineAsync(ct) ?? throw new EndOfStreamException("SSE stream ended prematurely.");

            if (line.Length == 0)
            {
                if (eventName == expectedEvent && data != null)
                    return data;

                eventName = null;
                data = null;
                continue;
            }

            if (line.StartsWith("event: ", StringComparison.Ordinal))
                eventName = line["event: ".Length..];
            else if (line.StartsWith("data: ", StringComparison.Ordinal))
                data = line["data: ".Length..];
        }
    }

    private class FakeWorkbenchBackend : IWorkbenchBackend
    {
        private bool visible;
        private bool shutdownRequested;

        public bool IsWindowVisible => visible;
        internal bool ShutdownRequested => shutdownRequested;

        public WorkbenchStatusSnapshot GetStatus() =>
            new("Gallery/Main", "1280x720@1.0", 0, 0, 1, visible, GetLatestAudit());

        public BridgeUiAuditReport GetLatestAudit() =>
            new("1280x720@1.0", "Gallery/Main", 0, 0, 5, []);

        public WorkbenchStorySummary[] GetStories() =>
            [new("Gallery/Main", "Gallery", true)];

        public byte[]? GetLatestFramePng() => null;

        public WorkbenchMountResult Mount(string storyId, string? viewportSpec) =>
            new(true, storyId, viewportSpec ?? "1280x720@1.0", 0, 0, GetLatestAudit(), null);

        public WorkbenchReloadResult Reload(string[]? projectPaths) =>
            new(true, "CollectibleAlc", "Demo.Stories", [], 45.0, 2, null, null, DateTimeOffset.UtcNow);

        public WorkbenchVerifyResult Verify(WorkbenchVerifyRequest request) =>
            new(true, "run-1", 1, 0, 0, 50.0, "/api/verify/run-1/contact-sheet.png",
                null, null, [], null, DateTimeOffset.UtcNow);

        public WorkbenchVerifyResult RunGallery(string[]? viewports, string? outDir) =>
            new(true, "run-g1", 1, 0, 0, 50.0, "/api/verify/run-g1/contact-sheet.png",
                null, null, [], null, DateTimeOffset.UtcNow);

        public WorkbenchInteractResult Interact(WorkbenchInteractRequest request) =>
            new(true, request.Action, request.Text ?? request.Key, "Default/btn", "btn", 50f, 50f, DateTimeOffset.UtcNow, null);

        public bool SetWindowVisible(bool value)
        {
            visible = value;
            return visible;
        }

        public void RequestShutdown() => shutdownRequested = true;
    }
}
