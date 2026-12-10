namespace AlvorKit;

/// <summary>Verifies describer relevance ordering, 3D spatial frustum snapshots, and BMP frame capture endpoints.</summary>
[TestClass]
public class BridgeSpatialTests
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    /// <summary>Verifies Ents sort by player/relevance by default, support distance sorting, and expose rich metadata.</summary>
    [TestMethod]
    public async Task DescriberAndRelevanceOrderingPinPlayerFirstAndSortByRelevanceOrDistance()
    {
        using var workspace = TempWorkspace.Create("alvor-bridge-relevance");
        using var rootHost = RootHost.Start();
        var graph = rootHost.Root.Get<InjectorScopeGraph>();

        var scope = graph.Scope<BridgeTestRootScope>(rootHost.Root, "World");
        using var context = new EntIdxContext();
        using var arena = new EntIdxArena(context);
        scope.Add(context);
        scope.Add(arena);

        var tree = arena.Alloc();
        tree.Name = "PineTree";
        tree.Position = (1f, 0f, 0f);

        var rifle = arena.Alloc();
        rifle.Name = "Rifle";
        rifle.Position = (5f, 0f, 0f);

        var elite = arena.Alloc();
        elite.Name = "Elite";
        elite.IsActor = true;
        elite.Health = 80f;
        elite.Position = (20f, 0f, 0f);

        var player = arena.Alloc();
        player.Name = "Chief";
        player.Health = 100f;
        player.Position = (0f, 0f, 0f);

        var camera = new BridgeCameraSnapshot(
            (0f, 0f, 1f),
            Vec3.UnitX,
            Vec3.UnitZ,
            Vec3.UnitZ,
            MathF.PI / 2f,
            1280,
            720,
            (Ent)player);

        using var bridge = new BridgeHost(graph, new("SpatialTest", 0, 1, workspace.Root));
        bridge.AddDescriber(new BridgeTestDescriber(player));
        bridge.AddSpatialView(new BridgeTestSpatialView(scope, camera));
        var session = bridge.Start();
        using var http = new HttpClient { BaseAddress = new(session.Url) };

        var scopes = await GetJsonAsync<BridgeScopeGraph>(http, "/api/scopes");
        var worldId = scopes.Nodes.Single(static n => n.Label == "World").Id;

        var byRelevance = await GetJsonAsync<BridgeScopeEnts>(http, $"/api/scopes/{worldId}/ents");
        Assert.IsTrue(byRelevance.HasSpatial);
        Assert.IsFalse(byRelevance.HasFrameCapture);
        Assert.IsNotNull(byRelevance.PlayerEntId);
        CollectionAssert.AreEqual(
            new[] { "Master Chief", "Elite", "Assault Rifle", "PineTree" },
            byRelevance.Ents.Select(static e => e.Label).ToArray());
        Assert.IsTrue(byRelevance.Ents[0].IsPlayer);
        Assert.AreEqual(byRelevance.PlayerEntId, byRelevance.Ents[0].Id);
        Assert.AreEqual("HP 100/100", byRelevance.Ents[0].Subtitle);
        CollectionAssert.AreEqual(new[] { "player", "enemy", "item", "prop" }, byRelevance.Categories);

        var byDistance = await GetJsonAsync<BridgeScopeEnts>(http, $"/api/scopes/{worldId}/ents?sort=distance");
        CollectionAssert.AreEqual(
            new[] { "Master Chief", "PineTree", "Assault Rifle", "Elite" },
            byDistance.Ents.Select(static e => e.Label).ToArray());

        var enemiesOnly = await GetJsonAsync<BridgeScopeEnts>(http, $"/api/scopes/{worldId}/ents?category=enemy");
        Assert.AreEqual(1, enemiesOnly.Matched);
        Assert.AreEqual("Elite", enemiesOnly.Ents[0].Label);

        var detail = await GetJsonAsync<BridgeEntDetail>(http, $"/api/scopes/{worldId}/ents/{byRelevance.PlayerEntId}");
        Assert.IsTrue(detail.IsPlayer);
        Assert.AreEqual("player", detail.Category);
        Assert.AreEqual("HP 100/100", detail.Subtitle);
        Assert.IsNotNull(detail.Position);
        Assert.AreEqual(0.6f, detail.Radius);
    }

    /// <summary>Verifies /api/scopes/{id}/spatial projects frustum coordinates, distance, links, and category filters.</summary>
    [TestMethod]
    public async Task SpatialEndpointProjectsCameraFrustumLinksAndFilters()
    {
        using var workspace = TempWorkspace.Create("alvor-bridge-spatial");
        using var rootHost = RootHost.Start();
        var graph = rootHost.Root.Get<InjectorScopeGraph>();

        var scope = graph.Scope<BridgeTestRootScope>(rootHost.Root, "Battle");
        using var context = new EntIdxContext();
        using var arena = new EntIdxArena(context);
        scope.Add(context);
        scope.Add(arena);

        var player = arena.Alloc();
        player.Name = "Chief";
        player.Position = (0f, 0f, 1f);

        var ahead = arena.Alloc();
        ahead.Name = "FrontElite";
        ahead.IsActor = true;
        ahead.Health = 90f;
        ahead.Position = (10f, 0f, 1f);
        ahead.Target = player;

        var behind = arena.Alloc();
        behind.Name = "RearElite";
        behind.IsActor = true;
        behind.Health = 45f;
        behind.Position = (-5f, 0f, 1f);

        var camera = new BridgeCameraSnapshot(
            (0f, 0f, 1f),
            Vec3.UnitX,
            Vec3.UnitZ,
            Vec3.UnitZ,
            MathF.PI / 2f,
            1600,
            900,
            (Ent)player);

        using var bridge = new BridgeHost(graph, new("SpatialViewTest", 0, 1, workspace.Root));
        bridge.AddDescriber(new BridgeTestDescriber(player));
        bridge.AddSpatialView(new BridgeTestSpatialView(scope, camera));
        var session = bridge.Start();
        using var http = new HttpClient { BaseAddress = new(session.Url) };

        var scopes = await GetJsonAsync<BridgeScopeGraph>(http, "/api/scopes");
        var scopeId = scopes.Nodes.Single(static n => n.Label == "Battle").Id;

        var spatial = await GetJsonAsync<BridgeSpatialSnapshot>(http, $"/api/scopes/{scopeId}/spatial");
        Assert.IsTrue(spatial.HasCamera);
        Assert.IsNotNull(spatial.Camera);
        Assert.AreEqual(1f, spatial.Camera.WorldUp[2], 0.001f);
        Assert.AreEqual(3, spatial.TotalCount);

        var frontEnt = spatial.Ents.Single(static e => e.Label == "FrontElite");
        Assert.IsTrue(frontEnt.InFrustum);
        Assert.IsNotNull(frontEnt.ScreenX);
        Assert.IsNotNull(frontEnt.ScreenY);
        Assert.AreEqual(0.5f, frontEnt.ScreenX.Value, 0.01f);
        Assert.AreEqual(0.5f, frontEnt.ScreenY.Value, 0.01f);
        Assert.AreEqual(10f, frontEnt.Distance, 0.01f);
        Assert.IsTrue(frontEnt.Links.Any(l => l.Name == "Target" && l.TargetId == spatial.Camera.PlayerEntId));

        var rearEnt = spatial.Ents.Single(static e => e.Label == "RearElite");
        Assert.IsFalse(rearEnt.InFrustum);
        Assert.IsNull(rearEnt.ScreenX);
        Assert.IsNull(rearEnt.ScreenY);

        var filtered = await GetJsonAsync<BridgeSpatialSnapshot>(http, $"/api/scopes/{scopeId}/spatial?category=enemy");
        Assert.AreEqual(2, filtered.Ents.Length);

        var excluded = await GetJsonAsync<BridgeSpatialSnapshot>(http, $"/api/scopes/{scopeId}/spatial?exclude=enemy");
        Assert.AreEqual(1, excluded.Ents.Length);
        Assert.IsTrue(excluded.Ents[0].IsPlayer);

        using var missing = await http.GetAsync("/api/scopes/999999/spatial");
        Assert.AreEqual(HttpStatusCode.NotFound, missing.StatusCode);
    }

    /// <summary>Verifies BMP encoding, downsampling, and /api/scopes/{id}/frame.bmp availability semantics.</summary>
    [TestMethod]
    public async Task BmpEncoderAndFrameEndpointProduceValidTopDownBmpAndHandleMissingCapture()
    {
        var rgba = new byte[4 * 2 * 4];
        rgba[0] = 240;
        rgba[1] = 120;
        rgba[2] = 60;
        rgba[3] = 255;

        var encoded = BridgeBmpEncoder.EncodeRgba(rgba, 4, 2, 2);
        Assert.AreEqual("image/bmp", encoded.ContentType);
        Assert.AreEqual((byte)'B', encoded.Bytes[0]);
        Assert.AreEqual((byte)'M', encoded.Bytes[1]);
        Assert.AreEqual(2, BinaryPrimitives.ReadInt32LittleEndian(encoded.Bytes.AsSpan(18, 4)));
        Assert.AreEqual(-1, BinaryPrimitives.ReadInt32LittleEndian(encoded.Bytes.AsSpan(22, 4)));
        Assert.AreEqual(60, encoded.Bytes[54]);
        Assert.AreEqual(120, encoded.Bytes[55]);
        Assert.AreEqual(240, encoded.Bytes[56]);

        Assert.ThrowsExactly<ArgumentException>(() => BridgeBmpEncoder.EncodeRgba(rgba, 0, 2, 2));

        var bgrBuffer = new byte[BridgeBmpEncoder.HeaderSize + 8 * 2];
        bgrBuffer[BridgeBmpEncoder.HeaderSize] = 11;
        bgrBuffer[BridgeBmpEncoder.HeaderSize + 1] = 22;
        bgrBuffer[BridgeBmpEncoder.HeaderSize + 2] = 33;
        var wrapped = BridgeBmpEncoder.WrapBottomUpBgr24(bgrBuffer, 2, 2);
        Assert.AreEqual("image/bmp", wrapped.ContentType);
        Assert.AreEqual((byte)'B', wrapped.Bytes[0]);
        Assert.AreEqual((byte)'M', wrapped.Bytes[1]);
        Assert.AreEqual(2, BinaryPrimitives.ReadInt32LittleEndian(wrapped.Bytes.AsSpan(18, 4)));
        Assert.AreEqual(2, BinaryPrimitives.ReadInt32LittleEndian(wrapped.Bytes.AsSpan(22, 4)));

        using var workspace = TempWorkspace.Create("alvor-bridge-frame");
        using var rootHost = RootHost.Start();
        var graph = rootHost.Root.Get<InjectorScopeGraph>();
        var scope = graph.Scope<BridgeTestRootScope>(rootHost.Root, "FrameScope");

        using var bridge = new BridgeHost(graph, new("FrameTest", 0, 1, workspace.Root));
        var session = bridge.Start();
        using var http = new HttpClient { BaseAddress = new(session.Url) };

        var scopes = await GetJsonAsync<BridgeScopeGraph>(http, "/api/scopes");
        var scopeId = scopes.Nodes.Single(static n => n.Label == "FrameScope").Id;

        using var beforeAttach = await http.GetAsync($"/api/scopes/{scopeId}/frame.bmp");
        Assert.AreEqual(HttpStatusCode.NotFound, beforeAttach.StatusCode);

        bridge.SetFrameCapture(new BridgeTestFrameCapture());

        using var response = await http.GetAsync($"/api/scopes/{scopeId}/frame.bmp?maxWidth=64");
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        Assert.AreEqual("image/bmp", response.Content.Headers.ContentType?.MediaType);
        var bytes = await response.Content.ReadAsByteArrayAsync();
        Assert.IsTrue(bytes.Length > 54);
        Assert.AreEqual((byte)'B', bytes[0]);
        Assert.AreEqual((byte)'M', bytes[1]);
        Assert.AreEqual(16, BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(18, 4)));
        Assert.AreEqual(-8, BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(22, 4)));

        graph.End(scope);
    }

    private static async Task<T> GetJsonAsync<T>(HttpClient http, string path)
    {
        using var response = await http.GetAsync(path);
        var body = await response.Content.ReadAsStringAsync();
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, $"GET {path} returned {(int)response.StatusCode}: {body}");
        return JsonSerializer.Deserialize<T>(body, JsonOptions)
            ?? throw new InvalidOperationException($"Null JSON response for {path}");
    }
}
