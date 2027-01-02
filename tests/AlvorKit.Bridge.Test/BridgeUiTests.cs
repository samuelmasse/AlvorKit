namespace AlvorKit;

/// <summary>Verifies AlvorBridge UI Debug View snapshots, ancestor scope lookup, and cross-scope Ent inspection.</summary>
[TestClass]
public class BridgeUiTests
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    /// <summary>Verifies /api/scopes/{id}/ui walks ancestor scopes, preserves Ent IDs, and links to Ent detail inspection.</summary>
    [TestMethod]
    public async Task UiEndpointResolvesAncestorUiRuntimeAndSharesEntIds()
    {
        using var workspace = TempWorkspace.Create("alvor-bridge-ui");
        using var rootHost = RootHost.Start();
        var graph = rootHost.Root.Get<InjectorScopeGraph>();

        using var uiRoot = new UiRoot();
        rootHost.Root.Add(uiRoot);
        var buttonEnt = uiRoot.Alloc();
        buttonEnt.TextFV = "PLAY";
        buttonEnt.ColorFV = new Vec4(0.1f, 0.2f, 0.3f, 0.9f);
        buttonEnt.IsSelectableFV = true;

        var worldScope = graph.Scope<BridgeTestRootScope>(rootHost.Root, "World");
        using var worldContext = new EntIdxContext();
        using var worldArena = new EntIdxArena(worldContext);
        worldScope.Add(worldContext);
        worldScope.Add(worldArena);
        var hero = worldArena.Alloc();
        hero.Name = "Hero";

        using var bridge = new BridgeHost(graph, new("UiTest", 0, 1, workspace.Root));
        bridge.AddUiView(new BridgeTestUiView(rootHost.Root, uiRoot, buttonEnt));
        var session = bridge.Start();
        using var http = new HttpClient { BaseAddress = new(session.Url) };

        var scopes = await GetJsonAsync<BridgeScopeGraph>(http, "/api/scopes");
        var rootId = scopes.Nodes.Single(static n => n.ParentId == null).Id;
        var worldId = scopes.Nodes.Single(static n => n.Label == "World").Id;

        var worldEnts = await GetJsonAsync<BridgeScopeEnts>(http, $"/api/scopes/{worldId}/ents");
        Assert.IsTrue(worldEnts.HasUi);

        var ui = await GetJsonAsync<BridgeUiSnapshot>(http, $"/api/scopes/{worldId}/ui");
        Assert.IsTrue(ui.HasUi);
        Assert.AreEqual(worldId, ui.ScopeId);
        Assert.AreEqual(rootId, ui.UiScopeId);
        Assert.AreEqual(1280, ui.CanvasWidth);
        Assert.AreEqual(720, ui.CanvasHeight);
        Assert.AreEqual(2, ui.TotalNodes);
        Assert.AreEqual(1, ui.Surfaces.Length);
        Assert.AreEqual("Order 1", ui.Surfaces[0].Name);
        Assert.AreEqual(1.5f, ui.Surfaces[0].Scale);

        var btnNode = ui.Surfaces[0].Nodes[1];
        Assert.AreEqual("Button", btnNode.Kind);
        Assert.AreEqual("\"PLAY\"", btnNode.Label);
        Assert.AreEqual("play-btn", btnNode.UiKey);
        Assert.AreEqual(ui.Surfaces[0].Nodes[0].Id, btnNode.ParentId);
        Assert.AreEqual(btnNode.Id, ui.HoveredEntId);
        CollectionAssert.AreEqual(new[] { 192f, 247f, 256f, 33f }, btnNode.Rect);
        CollectionAssert.AreEqual(new[] { 288f, 370.5f, 384f, 49.5f }, btnNode.ScreenRect);
        CollectionAssert.AreEqual(new[] { 8f, 4f, 8f, 4f }, btnNode.Padding);

        var detail = await GetJsonAsync<BridgeEntDetail>(http, $"/api/scopes/{ui.UiScopeId}/ents/{btnNode.Id}");
        Assert.IsTrue(detail.Alive);
        Assert.AreEqual(btnNode.Id, detail.Id);
        Assert.IsTrue(detail.Components.Any(static c => c.Name.EndsWith("TextFV", StringComparison.Ordinal)));
    }

    /// <summary>Verifies /api/scopes/{id}/ui returns empty HasUi=false when no UI runtime exists and 404 for unknown scopes.</summary>
    [TestMethod]
    public async Task UiEndpointHandlesMissingUiAndUnknownScope()
    {
        using var workspace = TempWorkspace.Create("alvor-bridge-ui-empty");
        using var rootHost = RootHost.Start();
        var graph = rootHost.Root.Get<InjectorScopeGraph>();

        using var bridge = new BridgeHost(graph, new("UiEmptyTest", 0, 1, workspace.Root));
        var session = bridge.Start();
        using var http = new HttpClient { BaseAddress = new(session.Url) };

        var scopes = await GetJsonAsync<BridgeScopeGraph>(http, "/api/scopes");
        var rootId = scopes.Nodes[0].Id;

        var ui = await GetJsonAsync<BridgeUiSnapshot>(http, $"/api/scopes/{rootId}/ui");
        Assert.IsFalse(ui.HasUi);
        Assert.AreEqual(0, ui.TotalNodes);
        Assert.AreEqual(0, ui.Surfaces.Length);

        using var missing = await http.GetAsync("/api/scopes/99999/ui");
        Assert.AreEqual(HttpStatusCode.NotFound, missing.StatusCode);
    }

    private static async Task<T> GetJsonAsync<T>(HttpClient http, string path)
    {
        using var response = await http.GetAsync(path);
        var body = await response.Content.ReadAsStringAsync();
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, $"GET {path} failed: {body}");
        var payload = JsonSerializer.Deserialize<T>(body, JsonOptions);
        Assert.IsNotNull(payload, $"GET {path} returned null JSON.");
        return payload;
    }

    private class BridgeTestUiView(InjectorScope ownerScope, UiRoot root, Ent button) : IBridgeUiView
    {
        public bool HasUi(InjectorScope scope) => ReferenceEquals(scope, ownerScope);

        public bool TryCaptureUi(InjectorScope scope, out BridgeUiCapture capture)
        {
            if (!ReferenceEquals(scope, ownerScope))
            {
                capture = default;
                return false;
            }

            var rootNode = new BridgeUiNodeCapture(
                (Ent)root,
                null,
                0,
                0,
                "Order 1",
                "Root",
                null,
                new(Vec2.Zero, new(640f, 480f)),
                new(Vec2.Zero, new(960f, 720f)),
                Vec4.Zero,
                Vec4.Zero,
                Vec4.Zero,
                null,
                null,
                [],
                1,
                "root-key");

            var buttonNode = new BridgeUiNodeCapture(
                button,
                (Ent)root,
                1,
                1,
                "\"PLAY\"",
                "Button",
                "PLAY",
                new(new(192f, 247f), new(448f, 280f)),
                new(new(288f, 370.5f), new(672f, 420f)),
                new(8f, 4f, 8f, 4f),
                Vec4.Zero,
                new(0.1f, 0.2f, 0.3f, 0.9f),
                null,
                "Center",
                ["hovered", "interactive"],
                0,
                "play-btn");

            var surface = new BridgeUiSurfaceCapture(
                "Order 1",
                1f,
                1.5f,
                new(Vec2.Zero, new(1280f, 720f)),
                new(853.33f, 480f),
                "UiRoot (Order 1)",
                "AlvorKit.UiRoot",
                [rootNode, buttonNode]);

            capture = new(1280, 720, new Vec2(350f, 390f), [surface]);
            return true;
        }
    }
}
