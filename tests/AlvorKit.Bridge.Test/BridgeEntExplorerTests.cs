namespace AlvorKit;

/// <summary>Verifies scoped ECS explorer endpoints, zero-boxing value formatting, and frame-pump marshaling.</summary>
[TestClass]
public class BridgeEntExplorerTests
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    /// <summary>Verifies /api/scopes/{id}/ents lists arenas, bags, component histograms, filters, and pagination cleanly.</summary>
    [TestMethod]
    public async Task ScopeEntsEndpointListsArenasBagsHistogramFiltersAndPagination()
    {
        using var workspace = TempWorkspace.Create("alvor-bridge-ents");
        using var rootHost = RootHost.Start();
        var graph = rootHost.Root.Get<InjectorScopeGraph>();

        var scope = graph.Scope<BridgeTestRootScope>(rootHost.Root, "World");
        var context = new EntIdxContext();
        var actorBag = new BridgeTestActorBag();
        var activeBag = new BridgeTestActiveActorBag();
        context.AddBag(actorBag);
        context.AddGatedBag(activeBag);
        var arena = new EntIdxArena(context);

        scope.Add(context);
        scope.Add(actorBag);
        scope.Add(activeBag);
        scope.Add(arena);

        var chief = arena.Alloc();
        chief.Name = "Chief";
        chief.Health = 100f;
        chief.Speed = 8;
        chief.IsActor = true;
        chief.IsActive = true;

        var grunt = arena.Alloc();
        grunt.Name = "Grunt";
        grunt.Health = 25f;
        grunt.IsActor = true;

        var crate = arena.Alloc();
        crate.Name = "Crate";

        using var bridge = new BridgeHost(graph, new("EntTest", 0, 1, workspace.Root));
        var session = bridge.Start();
        using var http = new HttpClient { BaseAddress = new(session.Url) };

        var scopes = await GetJsonAsync<BridgeScopeGraph>(http, "/api/scopes");
        var scopeNode = scopes.Nodes.Single(static n => n.Label == "World");
        Assert.AreEqual(3, scopeNode.EntCount);

        var allEnts = await GetJsonAsync<BridgeScopeEnts>(http, $"/api/scopes/{scopeNode.Id}/ents");
        Assert.AreEqual("Active", allEnts.Lifecycle);
        Assert.AreEqual(1, allEnts.Arenas.Length);
        Assert.AreEqual(3, allEnts.Arenas[0].Allocated);
        Assert.AreEqual(2, allEnts.Bags.Length);
        Assert.AreEqual(3, allEnts.TotalLive);
        Assert.AreEqual(3, allEnts.Matched);
        Assert.AreEqual(3, allEnts.Ents.Length);
        Assert.IsTrue(allEnts.Components.Any(static c => c.Name == "BridgeTestEnt.Name" && c.Storage == "Sparse" && c.Count == 3));
        Assert.IsTrue(allEnts.Components.Any(static c => c.Name == "BridgeTestEnt.Speed" && c.Storage == "Archetypal" && c.Count == 1));
        Assert.IsFalse(allEnts.Components.Any(static c => c.Name.Contains("BagIndex", StringComparison.Ordinal)));

        var activeOnly = await GetJsonAsync<BridgeScopeEnts>(http, $"/api/scopes/{scopeNode.Id}/ents?bag=BridgeTestActiveActorBag");
        Assert.AreEqual(1, activeOnly.Matched);
        StringAssert.Contains(activeOnly.Ents[0].Summary, "Chief");
        CollectionAssert.Contains(activeOnly.Ents[0].Bags, nameof(BridgeTestActiveActorBag));

        var withSpeed = await GetJsonAsync<BridgeScopeEnts>(http, $"/api/scopes/{scopeNode.Id}/ents?has=Speed");
        Assert.AreEqual(1, withSpeed.Matched);
        StringAssert.Contains(withSpeed.Ents[0].Summary, "Chief");

        var searchGrunt = await GetJsonAsync<BridgeScopeEnts>(http, $"/api/scopes/{scopeNode.Id}/ents?q=grunt");
        Assert.AreEqual(1, searchGrunt.Matched);
        StringAssert.Contains(searchGrunt.Ents[0].Summary, "Grunt");

        var paged = await GetJsonAsync<BridgeScopeEnts>(http, $"/api/scopes/{scopeNode.Id}/ents?offset=1&limit=1");
        Assert.AreEqual(3, paged.Matched);
        Assert.AreEqual(1, paged.Offset);
        Assert.AreEqual(1, paged.Limit);
        Assert.AreEqual(1, paged.Ents.Length);

        var arenaFiltered = await GetJsonAsync<BridgeScopeEnts>(http, $"/api/scopes/{scopeNode.Id}/ents?arena=EntIdxArena");
        Assert.AreEqual(3, arenaFiltered.Matched);

        graph.End(scope);
        arena.Dispose();
        context.Dispose();

        var ended = await GetJsonAsync<BridgeScopeEnts>(http, $"/api/scopes/{scopeNode.Id}/ents");
        Assert.AreEqual("Ended", ended.Lifecycle);
        Assert.AreEqual(0, ended.TotalLive);

        using var unknownScope = await http.GetAsync("/api/scopes/999999/ents");
        Assert.AreEqual(HttpStatusCode.NotFound, unknownScope.StatusCode);
    }

    /// <summary>Verifies Ent detail formats primitives, enums, archetypal fields, linked Ents, and cyclic objects.</summary>
    [TestMethod]
    public async Task EntDetailEndpointFormatsTypedValuesLinkedEntsAndHandlesDisposal()
    {
        using var workspace = TempWorkspace.Create("alvor-bridge-ent-detail");
        using var rootHost = RootHost.Start();
        var graph = rootHost.Root.Get<InjectorScopeGraph>();

        var scope = graph.Scope<BridgeTestRootScope>(rootHost.Root, "Mission");
        var context = new EntIdxContext();
        var actorBag = new BridgeTestActorBag();
        context.AddBag(actorBag);
        var arena = new EntIdxArena(context);
        scope.Add(context);
        scope.Add(actorBag);
        scope.Add(arena);

        var target = arena.Alloc();
        target.Name = "Elite";
        target.IsActor = true;

        var cyclicA = new BridgeTestCyclicNode("root");
        var cyclicB = new BridgeTestCyclicNode("child");
        cyclicA.Next = cyclicB;
        cyclicB.Next = cyclicA;

        var player = arena.Alloc();
        player.Name = "MasterChief";
        player.IsActor = true;
        player.Health = float.NaN;
        player.Precision = 3.25;
        player.Tick = 999L;
        player.Tier = 4;
        player.Score = 12.5m;
        player.Id = Guid.Parse("11111111-2222-3333-4444-555555555555");
        player.Faction = BridgeTestFaction.Unsc;
        player.Target = target;
        player.Targets = [target];
        player.Node = cyclicA;
        player.Numbers = [1, 2, 3];
        player.Speed = 12;

        using var bridge = new BridgeHost(graph, new("DetailTest", 0, 1, workspace.Root));
        var session = bridge.Start();
        using var http = new HttpClient { BaseAddress = new(session.Url) };

        var scopes = await GetJsonAsync<BridgeScopeGraph>(http, "/api/scopes");
        var scopeId = scopes.Nodes.Single(static n => n.Label == "Mission").Id;

        var listing = await GetJsonAsync<BridgeScopeEnts>(http, $"/api/scopes/{scopeId}/ents?q=MasterChief");
        var playerId = listing.Ents.Single().Id;

        var detail = await GetJsonAsync<BridgeEntDetail>(http, $"/api/scopes/{scopeId}/ents/{playerId}");
        Assert.IsTrue(detail.Alive);
        Assert.AreEqual(playerId, detail.Id);
        CollectionAssert.Contains(detail.Bags, nameof(BridgeTestActorBag));

        var speed = detail.Components.Single(static c => c.Name == "BridgeTestEnt.Speed");
        Assert.AreEqual("Archetypal", speed.Storage);
        Assert.AreEqual(12, speed.Value.GetInt32());

        var health = detail.Components.Single(static c => c.Name == "BridgeTestEnt.Health");
        Assert.AreEqual("NaN", health.Value.GetString());

        var faction = detail.Components.Single(static c => c.Name == "BridgeTestEnt.Faction");
        Assert.AreEqual("Unsc", faction.Value.GetString());

        var linkedTarget = detail.Components.Single(static c => c.Name == "BridgeTestEnt.Target");
        Assert.AreEqual("ent", linkedTarget.Value.GetProperty("kind").GetString());
        Assert.IsTrue(linkedTarget.Value.GetProperty("alive").GetBoolean());
        var targetId = linkedTarget.Value.GetProperty("id").GetString();
        Assert.IsNotNull(targetId);

        var targetDetail = await GetJsonAsync<BridgeEntDetail>(http, $"/api/scopes/{scopeId}/ents/{targetId}");
        StringAssert.Contains(targetDetail.Summary, "Elite");

        var targetsArray = detail.Components.Single(static c => c.Name == "BridgeTestEnt.Targets");
        Assert.AreEqual("entArray", targetsArray.Value.GetProperty("kind").GetString());
        Assert.AreEqual(1, targetsArray.Value.GetProperty("count").GetInt32());

        var nodeComp = detail.Components.Single(static c => c.Name == "BridgeTestEnt.Node");
        Assert.AreEqual("root", nodeComp.Value.GetProperty("Label").GetString());

        var numbersComp = detail.Components.Single(static c => c.Name == "BridgeTestEnt.Numbers");
        Assert.AreEqual(3, numbersComp.Value.GetArrayLength());

        // Disposing the target Ent makes its direct detail endpoint return 404 and marks references dead.
        target.Dispose();
        using var deadTargetResponse = await http.GetAsync($"/api/scopes/{scopeId}/ents/{targetId}");
        Assert.AreEqual(HttpStatusCode.NotFound, deadTargetResponse.StatusCode);

        var afterDispose = await GetJsonAsync<BridgeEntDetail>(http, $"/api/scopes/{scopeId}/ents/{playerId}");
        var deadLink = afterDispose.Components.Single(static c => c.Name == "BridgeTestEnt.Target");
        Assert.IsFalse(deadLink.Value.GetProperty("alive").GetBoolean());

        using var badEntId = await http.GetAsync($"/api/scopes/{scopeId}/ents/not-valid");
        Assert.AreEqual(HttpStatusCode.NotFound, badEntId.StatusCode);

        arena.Dispose();
        context.Dispose();
    }

    /// <summary>Verifies BridgeFramePump marshals ECS reads onto Drain(), allocates nothing when idle, and returns 503 on stall.</summary>
    [TestMethod]
    public async Task FramePumpMarshalsEcsReadsAllocatesNothingIdleAndHandlesTimeouts()
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(static () => new BridgeFramePump(0));

        using var workspace = TempWorkspace.Create("alvor-bridge-pump");
        using var rootHost = RootHost.Start();
        var graph = rootHost.Root.Get<InjectorScopeGraph>();

        var context = new EntIdxContext();
        var arena = new EntIdxArena(context);
        var ent = arena.Alloc();
        ent.Name = "Pumped";
        rootHost.Root.Add(context);
        rootHost.Root.Add(arena);

        var pump = new BridgeFramePump(200);

        // Idle Drain must perform zero heap allocations.
        pump.Drain();
        var before = GC.GetAllocatedBytesForCurrentThread();

        for (var i = 0; i < 100; i++)
            pump.Drain();

        Assert.AreEqual(0L, GC.GetAllocatedBytesForCurrentThread() - before);

        using var bridge = new BridgeHost(graph, new("PumpTest", 0, 1, workspace.Root), pump);
        var session = bridge.Start();
        using var http = new HttpClient { BaseAddress = new(session.Url) };

        var rootId = graph.Snapshot().RootId.Value;

        // Start an HTTP request and service it by pumping frames on a background loop.
        var requestTask = http.GetAsync($"/api/scopes/{rootId}/ents");

        while (!requestTask.IsCompleted)
        {
            pump.Drain();
            await Task.Delay(5);
        }

        using var okResponse = await requestTask;
        Assert.AreEqual(HttpStatusCode.OK, okResponse.StatusCode);

        var payload = JsonSerializer.Deserialize<BridgeScopeEnts>(
            await okResponse.Content.ReadAsStringAsync(),
            JsonOptions)!;
        Assert.AreEqual(1, payload.TotalLive);
        StringAssert.Contains(payload.Ents[0].Summary, "Pumped");

        // Without draining, the frame pump times out cleanly with 503 Service Unavailable.
        using var timeoutResponse = await http.GetAsync($"/api/scopes/{rootId}/ents");
        Assert.AreEqual(HttpStatusCode.ServiceUnavailable, timeoutResponse.StatusCode);

        pump.Cancel();
        Assert.IsTrue(pump.IsCanceled);

        arena.Dispose();
        context.Dispose();
    }

    /// <summary>Verifies dead Ent IDs are pruned cleanly when many Ents are created and disposed over time.</summary>
    [TestMethod]
    public async Task ScopeEntsPrunesDeadEntTableEntriesAcrossChurn()
    {
        using var workspace = TempWorkspace.Create("alvor-bridge-prune");
        using var rootHost = RootHost.Start();
        var graph = rootHost.Root.Get<InjectorScopeGraph>();

        var context = new EntIdxContext();
        var arena = new EntIdxArena(context);
        rootHost.Root.Add(context);
        rootHost.Root.Add(arena);

        using var bridge = new BridgeHost(graph, new("PruneTest", 0, 1, workspace.Root));
        var session = bridge.Start();
        using var http = new HttpClient { BaseAddress = new(session.Url) };
        var rootId = graph.Snapshot().RootId.Value;

        var transient = new EntPtrIdx[60];

        for (var i = 0; i < transient.Length; i++)
        {
            transient[i] = arena.Alloc();
            transient[i].Name = $"Temp-{i}";
        }

        var survivor = arena.Alloc();
        survivor.Name = "Survivor";

        var firstPass = await GetJsonAsync<BridgeScopeEnts>(http, $"/api/scopes/{rootId}/ents");
        Assert.AreEqual(61, firstPass.TotalLive);

        foreach (var ptr in transient)
            ptr.Dispose();

        var secondPass = await GetJsonAsync<BridgeScopeEnts>(http, $"/api/scopes/{rootId}/ents");
        Assert.AreEqual(1, secondPass.TotalLive);
        StringAssert.Contains(secondPass.Ents[0].Summary, "Survivor");

        var detail = await GetJsonAsync<BridgeEntDetail>(http, $"/api/scopes/{rootId}/ents/{secondPass.Ents[0].Id}");
        Assert.IsTrue(detail.Alive);

        arena.Dispose();
        context.Dispose();
    }

    /// <summary>Verifies math primitives omit swizzles, labels extract from tags, and IEntArenaSource works.</summary>
    [TestMethod]
    public async Task MathsFormattingIdentityExtractionAndArenaSourcesWorkCleanly()
    {
        using var workspace = TempWorkspace.Create("alvor-bridge-maths-source");
        using var rootHost = RootHost.Start();
        var graph = rootHost.Root.Get<InjectorScopeGraph>();

        var scope = graph.Scope<BridgeTestRootScope>(rootHost.Root, "Composite");
        using var rawArena = new EntArena();
        var cyborg = rawArena.Alloc();
        cyborg.Placement = new("Biped", @"characters\cyborg\cyborg", new(12.5f, -3.25f, 4f), new(0f, 0f, 0.707f, 0.707f));
        cyborg.Position = new(12.5f, -3.25f, 4f);
        cyborg.Orientation = new(0f, 0f, 0.707f, 0.707f);

        scope.Add(new BridgeTestArenaSource("UiRoot (Default)", rawArena));

        using var bridge = new BridgeHost(graph, new("MathsSource", 0, 1, workspace.Root));
        var session = bridge.Start();
        using var http = new HttpClient { BaseAddress = new(session.Url) };

        var scopes = await GetJsonAsync<BridgeScopeGraph>(http, "/api/scopes");
        var scopeNode = scopes.Nodes.Single(static n => n.Label == "Composite");
        Assert.AreEqual(1, scopeNode.EntCount);

        var listing = await GetJsonAsync<BridgeScopeEnts>(http, $"/api/scopes/{scopeNode.Id}/ents");
        Assert.AreEqual(1, listing.Arenas.Length);
        Assert.AreEqual("UiRoot (Default)", listing.Arenas[0].Name);
        Assert.AreEqual("cyborg", listing.Ents[0].Label);
        Assert.AreEqual("Biped", listing.Ents[0].Kind);
        Assert.AreEqual("UiRoot (Default)", listing.Ents[0].ArenaName);

        var detail = await GetJsonAsync<BridgeEntDetail>(http, $"/api/scopes/{scopeNode.Id}/ents/{listing.Ents[0].Id}");
        Assert.AreEqual("cyborg", detail.Label);
        Assert.AreEqual("Biped", detail.Kind);

        var pos = detail.Components.Single(static c => c.Name == "BridgeTestEnt.Position");
        Assert.AreEqual("vec3", pos.Value.GetProperty("kind").GetString());
        Assert.AreEqual(12.5f, pos.Value.GetProperty("x").GetSingle());
        Assert.IsFalse(pos.Value.TryGetProperty("Xx", out _));
        Assert.IsFalse(pos.Value.TryGetProperty("Normalized", out _));

        var placement = detail.Components.Single(static c => c.Name == "BridgeTestEnt.Placement");
        var nestedPos = placement.Value.GetProperty("Position");
        Assert.AreEqual("vec3", nestedPos.GetProperty("kind").GetString());
        Assert.IsFalse(nestedPos.TryGetProperty("Normalized", out _));
    }

    private static async Task<T> GetJsonAsync<T>(HttpClient http, string path)
    {
        var json = await http.GetStringAsync(path);
        return JsonSerializer.Deserialize<T>(json, JsonOptions)
            ?? throw new InvalidOperationException($"Null JSON payload for '{path}'.");
    }
}
