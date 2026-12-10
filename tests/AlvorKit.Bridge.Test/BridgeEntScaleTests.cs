namespace AlvorKit;

/// <summary>Verifies large-scope Bridge ECS Top-K paging, deferred descriptions, ID caching, and allocation bounds.</summary>
[TestClass]
public class BridgeEntScaleTests
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    /// <summary>Verifies IBridgeEntClassifier defers TryDescribe to materialized page rows and paginates deterministically.</summary>
    [TestMethod]
    public async Task LargeScopeClassifierDefersDescribeToPageAndPaginatesDeterministically()
    {
        using var workspace = TempWorkspace.Create("alvor-bridge-scale-page");
        using var rootHost = RootHost.Start();
        var graph = rootHost.Root.Get<InjectorScopeGraph>();

        var scope = graph.Scope<BridgeTestRootScope>(rootHost.Root, "Overworld");
        using var context = new EntIdxContext();
        var actorBag = new BridgeTestActorBag();
        context.AddBag(actorBag);
        using var activeArena = new EntIdxArena(context);
        using var bulkArena = new EntArena();

        var player = activeArena.Alloc();
        player.Name = "Hero";
        player.Position = (0f, 0f, 0f);

        for (var i = 0; i < 5; i++)
        {
            var actor = activeArena.Alloc();
            actor.Name = $"Actor-{i}";
            actor.IsActor = true;
            actor.Tier = (byte)(10 + i);
            actor.Position = (5f + i, 0f, 0f);
        }

        for (var i = 0; i < 2494; i++)
        {
            var prop = bulkArena.Alloc();
            prop.Tier = (byte)(i % 50);
        }

        scope.Add(context);
        scope.Add(actorBag);
        scope.Add(activeArena);
        scope.Add(new BridgeTestArenaSource("BulkArena", bulkArena));

        var classifier = new BridgeTestCountingClassifier(player);
        var camera = new BridgeCameraSnapshot((0f, 0f, 2f), Vec3.UnitX, Vec3.UnitZ, Vec3.UnitZ, MathF.PI / 2f, 1280, 720, (Ent)player);

        using var bridge = new BridgeHost(graph, new("ScalePageTest", 0, 1, workspace.Root));
        bridge.AddDescriber(classifier);
        bridge.AddSpatialView(new BridgeTestSpatialView(scope, camera));
        var session = bridge.Start();
        using var http = new HttpClient { BaseAddress = new(session.Url) };

        var scopes = await GetJsonAsync<BridgeScopeGraph>(http, "/api/scopes");
        var scopeId = scopes.Nodes.Single(static n => n.Label == "Overworld").Id;

        classifier.ResetCounts();
        var page1 = await GetJsonAsync<BridgeScopeEnts>(http, $"/api/scopes/{scopeId}/ents?offset=0&limit=25");
        Assert.AreEqual(2500, page1.TotalLive);
        Assert.AreEqual(2500, page1.Matched);
        Assert.AreEqual(25, page1.Ents.Length);
        Assert.AreEqual(2500, classifier.ClassifyCalls);
        Assert.AreEqual(25, classifier.DescribeCalls);
        Assert.AreEqual("Hero", page1.Ents[0].Label);
        Assert.IsTrue(page1.Ents[0].IsPlayer);
        Assert.AreEqual(5, page1.Ents.Count(static e => e.Category == "actor"));
        Assert.IsTrue(page1.Components.Any(static c => c.Name == "BridgeTestEnt.Tier"));
        Assert.IsTrue(page1.Components.Any(static c => c.Name == "BridgeTestEnt.Name"));

        classifier.ResetCounts();
        var page2 = await GetJsonAsync<BridgeScopeEnts>(http, $"/api/scopes/{scopeId}/ents?offset=25&limit=25");
        Assert.AreEqual(2500, page2.Matched);
        Assert.AreEqual(25, page2.Ents.Length);
        Assert.AreEqual(25, classifier.DescribeCalls);
        var page1Ids = page1.Ents.Select(static e => e.Id).ToHashSet(StringComparer.Ordinal);
        Assert.IsTrue(page2.Ents.All(e => !page1Ids.Contains(e.Id)));

        classifier.ResetCounts();
        var byId = await GetJsonAsync<BridgeScopeEnts>(http, $"/api/scopes/{scopeId}/ents?sort=id&offset=50&limit=10");
        Assert.AreEqual(2500, byId.Matched);
        Assert.AreEqual(10, byId.Ents.Length);
        Assert.AreEqual(10, classifier.DescribeCalls);

        classifier.ResetCounts();
        var actorsOnly = await GetJsonAsync<BridgeScopeEnts>(http, $"/api/scopes/{scopeId}/ents?category=actor");
        Assert.AreEqual(5, actorsOnly.Matched);
        Assert.AreEqual(5, actorsOnly.Ents.Length);
        Assert.AreEqual(5, classifier.DescribeCalls);

        var bagOnly = await GetJsonAsync<BridgeScopeEnts>(http, $"/api/scopes/{scopeId}/ents?bag=BridgeTestActorBag");
        Assert.AreEqual(5, bagOnly.Matched);
        Assert.IsTrue(bagOnly.Ents.All(static e => e.ArenaName == nameof(EntIdxArena)));
    }

    /// <summary>Verifies steady-state 10k-Ent list polls, spatial polls, and unchanged Ent ID lookups stay tightly allocation-bounded.</summary>
    [TestMethod]
    public void LargeScopeEntsSpatialAndIdCacheStayTightlyAllocationBounded()
    {
        using var rootHost = RootHost.Start();
        var graph = rootHost.Root.Get<InjectorScopeGraph>();
        var scope = graph.Scope<BridgeTestRootScope>(rootHost.Root, "HugeWorld");

        using var context = new EntIdxContext();
        using var activeArena = new EntIdxArena(context);
        using var bulkArena = new EntArena();

        var player = activeArena.Alloc();
        player.Name = "Hero";
        player.Position = (0f, 0f, 0f);

        var companion = activeArena.Alloc();
        companion.Name = "Scout";
        companion.IsActor = true;
        companion.Position = (10f, 0f, 0f);

        for (var i = 0; i < 9998; i++)
        {
            var prop = bulkArena.Alloc();
            prop.Tier = (byte)(i & 31);
        }

        scope.Add(context);
        scope.Add(activeArena);
        scope.Add(new BridgeTestArenaSource("Bulk", bulkArena));

        var classifier = new BridgeTestCountingClassifier(player);
        var camera = new BridgeCameraSnapshot((0f, 0f, 2f), Vec3.UnitX, Vec3.UnitZ, Vec3.UnitZ, MathF.PI / 2f, 1280, 720, (Ent)player);
        var extensions = new BridgeExtensions();
        extensions.AddDescriber(classifier);
        extensions.AddSpatialView(new BridgeTestSpatialView(scope, camera));

        var entTable = new BridgeEntTable();
        var scopeId = graph.Snapshot().Nodes.Single(static n => n.Label == "HugeWorld").Id.Value;
        var listQuery = new BridgeEntQuery(null, null, [], [], [], null, null, 0, 100);
        var spatialQuery = new BridgeEntQuery(null, null, [], ["prop"], [], null, null, 0, 100);

        // Warm up caches and JIT before measuring steady-state allocations.
        var warmList = BridgeEntInspector.InspectScopeEnts(graph, entTable, extensions, scopeId, listQuery);
        var warmSpatial = BridgeSpatialInspector.InspectSpatial(graph, entTable, extensions, scopeId, spatialQuery);
        Assert.IsNotNull(warmList);
        Assert.AreEqual(10000, warmList.TotalLive);
        Assert.AreEqual(100, warmList.Ents.Length);
        Assert.IsNotNull(warmSpatial);
        Assert.AreEqual(2, warmSpatial.Ents.Length);

        var listBefore = GC.GetAllocatedBytesForCurrentThread();
        var polledList = BridgeEntInspector.InspectScopeEnts(graph, entTable, extensions, scopeId, listQuery);
        var listAllocated = GC.GetAllocatedBytesForCurrentThread() - listBefore;
        Assert.IsNotNull(polledList);
        Assert.AreEqual(100, polledList.Ents.Length);
        Assert.IsTrue(listAllocated < 512 * 1024L, $"Expected <512 KB for 10k-Ent page poll, got {listAllocated} bytes.");

        var spatialBefore = GC.GetAllocatedBytesForCurrentThread();
        var polledSpatial = BridgeSpatialInspector.InspectSpatial(graph, entTable, extensions, scopeId, spatialQuery);
        var spatialAllocated = GC.GetAllocatedBytesForCurrentThread() - spatialBefore;
        Assert.IsNotNull(polledSpatial);
        Assert.AreEqual(2, polledSpatial.Ents.Length);
        Assert.IsTrue(spatialAllocated < 64 * 1024L, $"Expected <64 KB for 10k-Ent spatial poll, got {spatialAllocated} bytes.");

        // Steady-state unchanged Ent ID lookup must allocate zero bytes.
        var playerId = entTable.GetOrAssignId(scopeId, player, "Active", "BridgeTestArenaSource", "Hero", "Player");
        var idBefore = GC.GetAllocatedBytesForCurrentThread();

        for (var i = 0; i < 100; i++)
        {
            var same = entTable.GetOrAssignId(scopeId, player, "Active", "BridgeTestArenaSource", "Hero", "Player");
            Assert.AreEqual(playerId, same);
        }

        Assert.AreEqual(0L, GC.GetAllocatedBytesForCurrentThread() - idBefore);
    }

    private static async Task<T> GetJsonAsync<T>(HttpClient http, string path)
    {
        var json = await http.GetStringAsync(path);
        return JsonSerializer.Deserialize<T>(json, JsonOptions)
            ?? throw new InvalidOperationException($"Null JSON payload for '{path}'.");
    }
}
