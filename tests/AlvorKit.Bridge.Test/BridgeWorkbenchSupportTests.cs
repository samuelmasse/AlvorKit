namespace AlvorKit;

/// <summary>Verifies PNG frame capture, live SSE telemetry, session pairing, UI locator, and <c>/ui/interact</c>.</summary>
[TestClass]
public class BridgeWorkbenchSupportTests
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    /// <summary>Verifies PNG encoding from RGBA and BMP plus <c>GET /api/scopes/{id}/frame.png</c>.</summary>
    [TestMethod]
    public async Task FramePngEndpointAndEncoderProduceValidDecodedPng()
    {
        var rgba = new byte[4 * 2 * 4];
        rgba[0] = 240;
        rgba[1] = 120;
        rgba[2] = 60;
        rgba[3] = 255;

        var fromRgba = BridgePngEncoder.EncodeRgba(rgba, 4, 2, 2);
        Assert.AreEqual("image/png", fromRgba.ContentType);
        var decodedRgba = BigGustave.Png.Open(fromRgba.Bytes);
        Assert.AreEqual(2, decodedRgba.Width);
        Assert.AreEqual(1, decodedRgba.Height);
        var p0 = decodedRgba.GetPixel(0, 0);
        Assert.AreEqual((byte)240, p0.R);
        Assert.AreEqual((byte)120, p0.G);
        Assert.AreEqual((byte)60, p0.B);

        using var workspace = TempWorkspace.Create("alvor-bridge-png");
        using var rootHost = RootHost.Start();
        var graph = rootHost.Root.Get<InjectorScopeGraph>();
        var rootId = graph.GetId(rootHost.Root).Value;

        using var bridge = new BridgeHost(graph, new("PngTest", 0, 1, workspace.Root));
        bridge.SetFrameCapture(new BridgeTestFrameCapture());
        var session = bridge.Start();
        using var http = new HttpClient { BaseAddress = new(session.Url) };

        using var response = await http.GetAsync($"/api/scopes/{rootId}/frame.png?maxWidth=64");
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        Assert.AreEqual("image/png", response.Content.Headers.ContentType?.MediaType);

        var bytes = await response.Content.ReadAsByteArrayAsync();
        var png = BigGustave.Png.Open(bytes);
        Assert.AreEqual(16, png.Width);
        Assert.AreEqual(8, png.Height);
        var pixel = png.GetPixel(0, 0);
        Assert.AreEqual((byte)200, pixel.R);
        Assert.AreEqual((byte)100, pixel.G);
        Assert.AreEqual((byte)50, pixel.B);
    }

    /// <summary>Verifies <see cref="BridgeHost"/> publishes live <c>frame</c>, <c>audit</c>, and <c>interaction</c> SSE events.</summary>
    [TestMethod]
    public async Task LiveSseEventsStreamFrameAuditAndInteractionPayloads()
    {
        using var workspace = TempWorkspace.Create("alvor-bridge-live-sse");
        var injector = new Injector();
        var root = injector.Scope<BridgeTestRootScope>();
        var graph = new InjectorScopeGraph(root, "LiveTelemetry");

        using var host = new BridgeHost(graph, new("LiveTelemetry", 0, 1, workspace.Root));
        host.SetAlvorSenseSessionId("sense-pair-42");
        var session = host.Start();

        Assert.AreEqual("sense-pair-42", session.AlvorSenseSessionId);
        var discovered = new BridgeDiscovery(workspace.Root).Find(session.SessionId);
        Assert.AreEqual("sense-pair-42", discovered.AlvorSenseSessionId);

        using var http = new HttpClient { BaseAddress = new(session.Url) };
        var summaryJson = await http.GetStringAsync("/api/session");
        var summary = JsonSerializer.Deserialize<BridgeSessionSummary>(summaryJson, JsonOptions);
        Assert.IsNotNull(summary);
        Assert.AreEqual("sense-pair-42", summary.AlvorSenseSessionId);

        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        using var response = await http.GetAsync("/api/events", HttpCompletionOption.ResponseHeadersRead, cts.Token);
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);

        await using var stream = await response.Content.ReadAsStreamAsync(cts.Token);
        using var reader = new StreamReader(stream, Encoding.UTF8);

        await ReadRawEventAsync(reader, "scopes", cts.Token);
        await ReadRawEventAsync(reader, "timeline", cts.Token);

        host.PublishFrameEvent(new(7, 1280, 720, "HudStory", DateTimeOffset.UtcNow));
        host.PublishAuditEvent(new("1280x720@1.0", "HudStory", 0, 1, 14, []));
        host.PublishInteractionEvent(new("click-text", "Play", "Default/play-btn", "play-btn", 640f, 360f, DateTimeOffset.UtcNow));

        var frameJson = await ReadRawEventAsync(reader, "frame", cts.Token);
        var auditJson = await ReadRawEventAsync(reader, "audit", cts.Token);
        var interactJson = await ReadRawEventAsync(reader, "interaction", cts.Token);

        var frame = JsonSerializer.Deserialize<BridgeFrameEvent>(frameJson, JsonOptions);
        var audit = JsonSerializer.Deserialize<BridgeUiAuditReport>(auditJson, JsonOptions);
        var interaction = JsonSerializer.Deserialize<BridgeInteractionEvent>(interactJson, JsonOptions);

        Assert.IsNotNull(frame);
        Assert.AreEqual(7, frame.FrameNumber);
        Assert.AreEqual("HudStory", frame.Story);
        Assert.IsNotNull(audit);
        Assert.AreEqual(1, audit.WarningCount);
        Assert.IsNotNull(interaction);
        Assert.AreEqual("click-text", interaction.Action);
        Assert.AreEqual("play-btn", interaction.UiKey);
    }

    /// <summary>Verifies <see cref="BridgeUiLocator"/> text promotion, deduplication, indexing, key lookup, and tree formatting.</summary>
    [TestMethod]
    public void UiLocatorFindsPromotedButtonsKeysAndFormatsTree()
    {
        using var uiRoot = new UiRoot();
        var button1 = uiRoot.Alloc();
        var label1 = uiRoot.Alloc();
        var button2 = uiRoot.Alloc();
        var offscreen = uiRoot.Alloc();

        var capture = BuildTestCapture(uiRoot, button1, label1, button2, offscreen);

        var allPlay = BridgeUiLocator.FindAllByText(capture, "Play", false);
        Assert.AreEqual(2, allPlay.Length);
        Assert.AreEqual((Ent)button1, allPlay[0].Node.Ent);
        Assert.AreEqual("play-btn", allPlay[0].Node.UiKey);
        Assert.AreEqual(new Vec2(160f, 116f), allPlay[0].ScreenCenter);
        Assert.AreEqual((Ent)button2, allPlay[1].Node.Ent);

        Assert.IsTrue(BridgeUiLocator.TryFindByText(capture, "Play", true, 0, out var exact));
        Assert.AreEqual((Ent)button1, exact.Node.Ent);
        Assert.IsFalse(BridgeUiLocator.TryFindByText(capture, "Play", true, 1, out _));

        Assert.IsTrue(BridgeUiLocator.TryFindByText(capture, "Play", false, 1, out var second));
        Assert.AreEqual((Ent)button2, second.Node.Ent);

        Assert.IsTrue(BridgeUiLocator.TryFindByKey(capture, "play-btn", out var byKey));
        Assert.AreEqual((Ent)button1, byKey.Node.Ent);
        Assert.IsFalse(BridgeUiLocator.TryFindByKey(capture, "offscreen-btn", out _));

        var fullTree = BridgeUiLocator.FormatTree(capture, false);
        var visibleTree = BridgeUiLocator.FormatTree(capture, true);
        StringAssert.Contains(fullTree, "#offscreen-btn");
        Assert.IsFalse(visibleTree.Contains("#offscreen-btn", StringComparison.Ordinal));
        StringAssert.Contains(visibleTree, "#play-btn");
    }

    /// <summary>Verifies <c>POST /api/scopes/{id}/ui/interact</c> resolves targets with and without an input driver.</summary>
    [TestMethod]
    public async Task UiInteractEndpointResolvesTargetsAndInvokesDriverWhenRegistered()
    {
        using var workspace = TempWorkspace.Create("alvor-bridge-interact");
        using var rootHost = RootHost.Start();
        using var uiRoot = new UiRoot();
        var button1 = uiRoot.Alloc();
        var label1 = uiRoot.Alloc();
        var button2 = uiRoot.Alloc();
        var offscreen = uiRoot.Alloc();
        var capture = BuildTestCapture(uiRoot, button1, label1, button2, offscreen);

        var graph = rootHost.Root.Get<InjectorScopeGraph>();
        var rootId = graph.GetId(rootHost.Root).Value;

        using var bridge = new BridgeHost(graph, new("InteractTest", 0, 1, workspace.Root));
        bridge.AddUiView(new StaticUiView(rootHost.Root, capture));
        var session = bridge.Start();
        using var http = new HttpClient { BaseAddress = new(session.Url) };

        using var unauth = await http.PostAsync(
            $"/api/scopes/{rootId}/ui/interact",
            new StringContent("{\"action\":\"click-text\",\"text\":\"Play\"}", Encoding.UTF8, "application/json"));
        Assert.AreEqual(HttpStatusCode.Unauthorized, unauth.StatusCode);

        var resolveOnly = await PostInteractAsync(
            http, session.Token, rootId, new BridgeUiInteractRequest("click-text", "Play", null, true, 0));
        Assert.IsFalse(resolveOnly.Executed);
        Assert.AreEqual("play-btn", resolveOnly.UiKey);
        Assert.AreEqual(160f, resolveOnly.Center[0], 0.1f);
        Assert.AreEqual(116f, resolveOnly.Center[1], 0.1f);

        var driver = new RecordingInputDriver();
        bridge.SetUiInputDriver(driver);

        var clicked = await PostInteractAsync(
            http, session.Token, rootId, new BridgeUiInteractRequest("click-id", null, "play-btn", true, 0));
        Assert.IsTrue(clicked.Executed);
        Assert.AreEqual(new Vec2(160f, 116f), driver.LastClick);

        var hovered = await PostInteractAsync(
            http, session.Token, rootId, new BridgeUiInteractRequest("hover-text", "Playground", null, false, 0));
        Assert.IsTrue(hovered.Executed);
        Assert.AreEqual(new Vec2(160f, 166f), driver.LastHover);
    }

    private static BridgeUiCapture BuildTestCapture(UiRoot root, Ent button1, Ent label1, Ent button2, Ent offscreen)
    {
        var nodes = new BridgeUiNodeCapture[]
        {
            new((Ent)root, null, 0, 0, "Default", "Root", null, new(Vec2.Zero, new(1280f, 720f)),
                new(Vec2.Zero, new(1280f, 720f)), Vec4.Zero, Vec4.Zero, Vec4.Zero, null, null, [], 3, null),
            new(button1, (Ent)root, 1, 1, "Button", "Button", null, new(new(100f, 100f), new(220f, 132f)),
                new(new(100f, 100f), new(220f, 132f)), Vec4.Zero, Vec4.Zero, Vec4.One, null, null, ["interactive"], 1, "play-btn"),
            new(label1, button1, 2, 2, "\"Play\"", "Text", "Play", new(new(108f, 106f), new(212f, 126f)),
                new(new(108f, 106f), new(212f, 126f)), Vec4.Zero, Vec4.Zero, Vec4.Zero, null, null, [], 0, null),
            new(button2, (Ent)root, 1, 3, "\"Playground\"", "Button", "Playground", new(new(100f, 150f), new(220f, 182f)),
                new(new(100f, 150f), new(220f, 182f)), Vec4.Zero, Vec4.Zero, Vec4.One, null, null, ["interactive"], 0, "playground-btn"),
            new(offscreen, (Ent)root, 1, 4, "\"Hidden\"", "Button", "Hidden", new(new(1500f, 100f), new(1620f, 132f)),
                new(new(1500f, 100f), new(1620f, 132f)), Vec4.Zero, Vec4.Zero, Vec4.One, null, null, ["interactive"], 0, "offscreen-btn"),
        };
        var surface = new BridgeUiSurfaceCapture(
            "Default", 0f, 1f, new(Vec2.Zero, new(1280f, 720f)), new(1280f, 720f), "UiRoot (Default)", "AlvorKit.UiRoot", nodes);
        return new(1280, 720, null, [surface]);
    }

    private static async Task<BridgeUiInteractResult> PostInteractAsync(
        HttpClient http, string token, long scopeId, BridgeUiInteractRequest payload)
    {
        using var message = new HttpRequestMessage(HttpMethod.Post, $"/api/scopes/{scopeId}/ui/interact");
        message.Headers.Add("X-Bridge-Token", token);
        message.Content = new StringContent(JsonSerializer.Serialize(payload, BridgeJson.Compact), Encoding.UTF8, "application/json");
        using var response = await http.SendAsync(message);
        var body = await response.Content.ReadAsStringAsync();
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, body);
        var result = JsonSerializer.Deserialize<BridgeUiInteractResult>(body, JsonOptions);
        Assert.IsNotNull(result);
        return result;
    }

    private static async Task<string> ReadRawEventAsync(StreamReader reader, string expectedEvent, CancellationToken ct)
    {
        string? eventName = null;
        string? data = null;

        while (true)
        {
            var line = await reader.ReadLineAsync(ct) ?? throw new EndOfStreamException("SSE ended early.");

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

    private class StaticUiView(InjectorScope owner, BridgeUiCapture capture) : IBridgeUiView
    {
        public bool HasUi(InjectorScope scope) => ReferenceEquals(scope, owner);

        public bool TryCaptureUi(InjectorScope scope, out BridgeUiCapture result)
        {
            if (ReferenceEquals(scope, owner))
            {
                result = capture;
                return true;
            }

            result = default;
            return false;
        }
    }

    private class RecordingInputDriver : IBridgeUiInputDriver
    {
        private Vec2 lastClick;
        private Vec2 lastHover;

        internal Vec2 LastClick => lastClick;
        internal Vec2 LastHover => lastHover;

        public bool TryHover(Vec2 screenPosition, out string? error)
        {
            lastHover = screenPosition;
            error = null;
            return true;
        }

        public bool TryClick(Vec2 screenPosition, out string? error)
        {
            lastClick = screenPosition;
            error = null;
            return true;
        }
    }
}
