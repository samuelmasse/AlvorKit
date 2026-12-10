namespace AlvorKit;

/// <summary>End-to-end tests covering auth, live Ent mutation, clock control, logs, actions, GPU, perf, sections, and diff.</summary>
[TestClass]
public class BridgeRoadmapTests
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    /// <summary>Verifies token auth, sparse/archetypal/Indexed/UI live mutation, mutation hook, unset, and Ent disposal.</summary>
    [TestMethod]
    public async Task LiveEntMutationSupportsPrimitivesVectorsEnumsIndexedUnsetDisposeAndHook()
    {
        using var workspace = TempWorkspace.Create("alvor-bridge-mut");
        using var rootHost = RootHost.Start();
        var graph = rootHost.Root.Get<InjectorScopeGraph>();

        using var context = new EntIdxContext();
        var activeBag = new BridgeTestActiveActorBag();
        context.AddGatedBag(activeBag);
        using var arena = new EntIdxArena(context);
        using var uiRoot = new UiRoot();
        rootHost.Root.Add(context);
        rootHost.Root.Add(arena);
        rootHost.Root.Add(activeBag);
        rootHost.Root.Add(uiRoot);

        var hero = arena.Alloc();
        hero.Name = "Chief";
        hero.Health = 75f;
        hero.IsActor = true;
        hero.IsActive = false;
        hero.Faction = BridgeTestFaction.Unsc;
        hero.Position = new Vec3(1f, 2f, 3f);
        hero.WorldPosition = new Vec3d(100.5, -20.25, 64.0);
        hero.HitBox = new Box3d(new(-0.3, -0.3, -1.62), new(0.3, 0.3, 0.18));
        hero.Speed = 5;

        var uiEnt = uiRoot.Alloc();
        uiEnt.TextFV = "OldText";
        uiEnt.AlignmentFV = Alignment.Left;

        var hook = new TestMutationHook();
        var setup = new BridgeSetup(new BridgeHostOptions("MutDemo", 0, workspace.Root))
            .WithMutationHook(hook);
        setup.Apply(rootHost.Root);

        var bridge = rootHost.Root.Get<BridgeHost>();
        var pump = rootHost.Root.Get<BridgeFramePump>();
        var session = bridge.Session;
        using var cts = new CancellationTokenSource();
        var pumpTask = RunPumpLoopAsync(pump, cts.Token);

        try
        {
            using var http = new HttpClient { BaseAddress = new(session.Url) };
            var scopes = await GetJsonAsync<BridgeScopeGraph>(http, "/api/scopes");
            var rootId = scopes.Nodes[0].Id;
            var ents = await GetJsonAsync<BridgeScopeEnts>(http, $"/api/scopes/{rootId}/ents");
            var heroId = ents.Ents.Single(e => e.Label == "Chief").Id;
            var uiId = ents.Ents.Single(e => e.ArenaName == nameof(UiRoot) && e.Id != heroId && (e.Label ?? "").Contains("OldText")).Id;

            /* Unauthenticated POST and wrong token both return 401 */
            using var unauth = await http.PostAsync(
                $"/api/scopes/{rootId}/ents/{heroId}/components/Health",
                new StringContent("{\"value\":99}", Encoding.UTF8, "application/json"));
            Assert.AreEqual(HttpStatusCode.Unauthorized, unauth.StatusCode);

            using var wrongTok = await SendAuthedAsync(
                http, HttpMethod.Post, $"/api/scopes/{rootId}/ents/{heroId}/components/Health", "bad-token", "{\"value\":99}");
            Assert.AreEqual(HttpStatusCode.Unauthorized, wrongTok.StatusCode);

            /* Valid edits: float, string, enum, Vec3, archetypal int, Indexed bag trigger */
            Assert.AreEqual(0, activeBag.Count);
            await PostOkAsync(http, $"/api/scopes/{rootId}/ents/{heroId}/components/Health", session.Token, "{\"value\":125.5}");
            await PostOkAsync(http, $"/api/scopes/{rootId}/ents/{heroId}/components/Name", session.Token, "{\"value\":\"Spartan\"}");
            await PostOkAsync(http, $"/api/scopes/{rootId}/ents/{heroId}/components/Faction", session.Token, "{\"value\":\"Covenant\"}");
            await PostOkAsync(http, $"/api/scopes/{rootId}/ents/{heroId}/components/Position", session.Token, "{\"value\":[10,20,30]}");
            await PostOkAsync(http, $"/api/scopes/{rootId}/ents/{heroId}/components/WorldPosition", session.Token, "{\"value\":[1234.5,-56.75,90.25]}");
            await PostOkAsync(
                http,
                $"/api/scopes/{rootId}/ents/{heroId}/components/HitBox",
                session.Token,
                "{\"value\":{\"min\":[-1,-1,-2],\"max\":[1,1,2]}}");
            await PostOkAsync(http, $"/api/scopes/{rootId}/ents/{heroId}/components/Speed", session.Token, "{\"value\":42}");
            await PostOkAsync(http, $"/api/scopes/{rootId}/ents/{heroId}/components/IsActive", session.Token, "{\"value\":true}");

            Assert.AreEqual(125.5f, hero.Health);
            Assert.AreEqual("Spartan", hero.Name);
            Assert.AreEqual(BridgeTestFaction.Covenant, hero.Faction);
            Assert.AreEqual(new Vec3(10f, 20f, 30f), hero.Position);
            Assert.AreEqual(new Vec3d(1234.5, -56.75, 90.25), hero.WorldPosition);
            Assert.AreEqual(new Box3d(new(-1, -1, -2), new(1, 1, 2)), hero.HitBox);
            Assert.AreEqual(42, hero.Speed);

            var heroDetail = await GetJsonAsync<BridgeEntDetail>(http, $"/api/scopes/{rootId}/ents/{heroId}");
            var worldPosComp = heroDetail.Components.Single(static c => c.Name.EndsWith("WorldPosition", StringComparison.Ordinal));
            var hitBoxComp = heroDetail.Components.Single(static c => c.Name.EndsWith("HitBox", StringComparison.Ordinal));
            Assert.IsTrue(worldPosComp.Editable);
            Assert.IsTrue(hitBoxComp.Editable);
            Assert.AreEqual("box3", hitBoxComp.Value.GetProperty("kind").GetString());
            Assert.IsTrue(hero.IsActive);
            Assert.AreEqual(1, activeBag.Count);
            Assert.IsTrue(hook.Events.Any(static e => e.Contains("Health", StringComparison.Ordinal)));

            /* UI wrapper edits via BridgeEngineValueParser (UiText + UiProp<Alignment>) */
            var uiDetailBefore = await GetJsonAsync<BridgeEntDetail>(http, $"/api/scopes/{rootId}/ents/{uiId}");
            var alignComp = uiDetailBefore.Components.Single(static c => c.Name.EndsWith("AlignmentFV", StringComparison.Ordinal));
            Assert.IsTrue(alignComp.Editable);
            Assert.IsNotNull(alignComp.EnumValues);
            CollectionAssert.Contains(alignComp.EnumValues, "Center");

            await PostOkAsync(http, $"/api/scopes/{rootId}/ents/{uiId}/components/TextFV", session.Token, "{\"value\":\"PLAY NOW\"}");
            await PostOkAsync(http, $"/api/scopes/{rootId}/ents/{uiId}/components/AlignmentFV", session.Token, "{\"value\":\"Center\"}");
            Assert.AreEqual("PLAY NOW", uiEnt.TextFV.Resolve().ToString());
            Assert.AreEqual(Alignment.Center, uiEnt.AlignmentFV.Resolve());

            /* Unset sparse component */
            await PostOkAsync(http, $"/api/scopes/{rootId}/ents/{heroId}/components/IsActive", session.Token, "{\"unset\":true}");
            Assert.IsFalse(hero.HasIsActive);
            Assert.AreEqual(0, activeBag.Count);

            /* DELETE disposes Ent via Authorization: Bearer header */
            using var delReq = new HttpRequestMessage(HttpMethod.Delete, $"/api/scopes/{rootId}/ents/{heroId}");
            delReq.Headers.Add("Authorization", $"Bearer {session.Token}");
            using var delResp = await http.SendAsync(delReq);
            Assert.AreEqual(HttpStatusCode.OK, delResp.StatusCode);
            Assert.IsFalse(hero.IsAlive);

            using var afterDel = await http.GetAsync($"/api/scopes/{rootId}/ents/{heroId}");
            Assert.AreEqual(HttpStatusCode.NotFound, afterDel.StatusCode);
        }
        finally
        {
            cts.Cancel();
            await pumpTask;
            rootHost.Root.Get<RootScripts>().Remove(rootHost.Root.Get<RootBridgeScript>());
        }
    }

    /// <summary>Verifies GET/POST /api/clock pause, stepTicks, timeScale, and validation.</summary>
    [TestMethod]
    public async Task ClockEndpointSupportsPauseStepAndTimeScale()
    {
        using var workspace = TempWorkspace.Create("alvor-bridge-clock");
        var injector = new Injector();
        var root = injector.Scope<BridgeTestRootScope>();
        var graph = new InjectorScopeGraph(root, "ClockDemo");
        var clock = new TestClockControl();

        using var host = new BridgeHost(graph, new("ClockDemo", 0, workspace.Root));
        host.SetClockControl(clock);
        var session = host.Start();
        using var http = new HttpClient { BaseAddress = new(session.Url) };

        var summary = await GetJsonAsync<BridgeSessionSummary>(http, "/api/session");
        Assert.IsTrue(summary.HasClock);

        var initial = await GetJsonAsync<BridgeClockState>(http, "/api/clock");
        Assert.IsTrue(initial.Available);
        Assert.IsFalse(initial.Paused);
        Assert.AreEqual(1f, initial.TimeScale);

        var pausedJson = await PostOkAsync(http, "/api/clock", session.Token, "{\"paused\":true,\"timeScale\":0.5,\"stepTicks\":4}");
        var updated = JsonSerializer.Deserialize<BridgeClockState>(pausedJson, JsonOptions)!;
        Assert.IsTrue(updated.Paused);
        Assert.AreEqual(0.5f, updated.TimeScale);
        Assert.AreEqual(4L, updated.TickCount);

        using var badScale = await SendAuthedAsync(http, HttpMethod.Post, "/api/clock", session.Token, "{\"timeScale\":-2}");
        Assert.AreEqual(HttpStatusCode.BadRequest, badScale.StatusCode);
    }

    /// <summary>Verifies live Log.Published forwarding to GET /api/logs and SSE /api/events?logs=true.</summary>
    [TestMethod]
    public async Task LogsEndpointAndSseStreamLivePublishedLogs()
    {
        using var workspace = TempWorkspace.Create("alvor-bridge-logs");
        using var logRuntime = new LogRuntime(TextWriter.Null);
        var injector = new Injector();
        var root = injector.Scope<BridgeTestRootScope>();
        var graph = new InjectorScopeGraph(root, "LogDemo");

        using var host = new BridgeHost(graph, new("LogDemo", 0, workspace.Root));
        logRuntime.Log.Published += entry => host.RecordLog(
            new DateTimeOffset(DateTime.SpecifyKind(entry.TimeUtc, DateTimeKind.Utc)),
            entry.Level.ToString(),
            entry.File,
            entry.Line,
            entry.Message);

        var session = host.Start();
        using var http = new HttpClient { BaseAddress = new(session.Url) };

        logRuntime.Log.Info("Startup complete");
        logRuntime.Log.Warn("Low memory warning");
        logRuntime.Log.Error("Shader compile failed");
        logRuntime.Flush();

        var allLogs = await GetJsonAsync<BridgeLogPage>(http, "/api/logs");
        Assert.AreEqual(3, allLogs.Entries.Length);

        var warnPlus = await GetJsonAsync<BridgeLogPage>(http, "/api/logs?level=Warn");
        Assert.AreEqual(2, warnPlus.Entries.Length);
        Assert.IsTrue(warnPlus.Entries.All(static e => e.Level is "Warn" or "Error"));

        var searched = await GetJsonAsync<BridgeLogPage>(http, "/api/logs?q=Shader");
        Assert.AreEqual(1, searched.Entries.Length);
        StringAssert.Contains(searched.Entries[0].Message, "Shader compile failed");

        /* SSE stream with logs=true emits initial logs and live logEntry batch */
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        using var sseResp = await http.GetAsync("/api/events?logs=true", HttpCompletionOption.ResponseHeadersRead, cts.Token);
        await using var stream = await sseResp.Content.ReadAsStreamAsync(cts.Token);
        using var reader = new StreamReader(stream, Encoding.UTF8);

        var initialEvents = new Dictionary<string, string>();

        while (!initialEvents.ContainsKey("logs"))
        {
            var (evName, data) = await ReadSseAsync(reader, cts.Token);
            initialEvents[evName] = data;
        }

        var initPage = JsonSerializer.Deserialize<BridgeLogPage>(initialEvents["logs"], JsonOptions)!;
        Assert.AreEqual(3, initPage.Entries.Length);

        logRuntime.Log.Error("Live streamed error");
        logRuntime.Flush();

        var (liveName, liveData) = await ReadSseAsync(reader, cts.Token);
        Assert.AreEqual("logEntry", liveName);
        var batch = JsonSerializer.Deserialize<BridgeLogEntry[]>(liveData, JsonOptions)!;
        Assert.AreEqual(1, batch.Length);
        StringAssert.Contains(batch[0].Message, "Live streamed error");
    }

    /// <summary>Verifies actions discovery/invocation, GPU layer inspection, rolling perf stats, and custom sections.</summary>
    [TestMethod]
    public async Task ActionsGpuPerfAndSectionsEndpointsReturnStructuredData()
    {
        using var workspace = TempWorkspace.Create("alvor-bridge-diag");
        var injector = new Injector();
        var root = injector.Scope<BridgeTestRootScope>();
        var graph = new InjectorScopeGraph(root, "DiagDemo");

        using var host = new BridgeHost(graph, new("DiagDemo", 0, workspace.Root));
        host.AddAction(
            new("echo", "Echoes text", "Test", [new("msg", "string", true, "Message", null)]),
            args =>
            {
                var msg = args.TryGetProperty("msg", out var p) ? p.GetString() : "";
                return new(true, $"Echo: {msg}", new { echoed = msg });
            });
        host.AddGpuInspector(new TestGpuInspector());
        host.AddPerfProvider(new TestPerfProvider());
        host.AddSectionProvider(new TestSectionProvider());
        host.RecordFramePerf(16.0, 4.0, 9.0, 1.0, 2048);
        host.RecordFramePerf(20.0, 5.0, 11.0, 1.0, 4096);

        var session = host.Start();
        using var http = new HttpClient { BaseAddress = new(session.Url) };
        var scopes = await GetJsonAsync<BridgeScopeGraph>(http, "/api/scopes");
        var rootId = scopes.Nodes[0].Id;

        /* Actions */
        var summary = await GetJsonAsync<BridgeSessionSummary>(http, "/api/session");
        Assert.IsTrue(summary.HasActions);
        var actionsDoc = await http.GetStringAsync("/api/actions");
        StringAssert.Contains(actionsDoc, "\"echo\"");
        var actJson = await PostOkAsync(http, "/api/actions/echo", session.Token, "{\"args\":{\"msg\":\"hello\"}}");
        StringAssert.Contains(actJson, "Echo: hello");

        /* GPU */
        var scopeEnts = await GetJsonAsync<BridgeScopeEnts>(http, $"/api/scopes/{rootId}/ents");
        Assert.IsTrue(scopeEnts.HasGpu);
        Assert.AreEqual(1, scopeEnts.Sections.Length);
        var gpu = await GetJsonAsync<BridgeGpuSnapshot>(http, $"/api/scopes/{rootId}/gpu");
        Assert.AreEqual(1, gpu.Layers.Length);
        Assert.AreEqual(12, gpu.Totals.Textures);
        Assert.AreEqual(19, gpu.Totals.Total);

        /* Perf */
        var perf = await GetJsonAsync<BridgePerfSnapshot>(http, "/api/perf");
        Assert.AreEqual(2, perf.SampleCount);
        Assert.AreEqual(18.0, perf.Summary.AvgFrameMs);
        Assert.AreEqual(20.0, perf.Summary.MaxFrameMs);
        Assert.IsNotNull(perf.Extra);
        Assert.IsTrue(perf.Extra.ContainsKey("drawCalls"));

        /* Custom Section */
        var secList = await GetJsonAsync<BridgeScopeSections>(http, $"/api/scopes/{rootId}/sections");
        Assert.AreEqual(1, secList.Sections.Length);
        Assert.AreEqual("scripts", secList.Sections[0].Name);
        var secBody = await http.GetStringAsync($"/api/scopes/{rootId}/sections/scripts");
        StringAssert.Contains(secBody, "\"Clock\":42");
    }

    /// <summary>Verifies baseline snapshot capture and before/after state diffing across added, removed, and modified Ents.</summary>
    [TestMethod]
    public async Task SnapshotAndDiffEndpointsDetectAddedRemovedAndChangedState()
    {
        using var workspace = TempWorkspace.Create("alvor-bridge-diff");
        var injector = new Injector();
        var root = injector.Scope<BridgeTestRootScope>();
        var graph = new InjectorScopeGraph(root, "DiffDemo");

        using var arena = new EntArena();
        root.Add(arena);
        var entA = arena.Alloc();
        entA.Name = "Alpha";
        entA.Health = 100f;

        var entB = arena.Alloc();
        entB.Name = "Bravo";
        entB.Health = 50f;

        using var host = new BridgeHost(graph, new("DiffDemo", 0, workspace.Root));
        var session = host.Start();
        using var http = new HttpClient { BaseAddress = new(session.Url) };
        var scopes = await GetJsonAsync<BridgeScopeGraph>(http, "/api/scopes");
        var rootId = scopes.Nodes[0].Id;

        var snapJson = await PostOkAsync(http, $"/api/scopes/{rootId}/snapshots", session.Token, "{}");
        var snap = JsonSerializer.Deserialize<BridgeDiffSnapshotInfo>(snapJson, JsonOptions)!;
        Assert.AreEqual(2, snap.EntCount);

        /* Mutate entA, dispose entB, allocate entC */
        entA.Health = 25f;
        entA.Tier = 3;
        entB.Dispose();
        var entC = arena.Alloc();
        entC.Name = "Charlie";

        var diffJson = await PostOkAsync(
            http, $"/api/scopes/{rootId}/diff", session.Token, $"{{\"snapshotId\":\"{snap.SnapshotId}\"}}");
        var diff = JsonSerializer.Deserialize<BridgeDiffResult>(diffJson, JsonOptions)!;
        Assert.AreEqual(1, diff.AddedEnts);
        Assert.AreEqual(1, diff.RemovedEnts);
        Assert.AreEqual(1, diff.ChangedEnts);

        var changed = diff.Diffs.Single(static d => d.Status == "changed");
        Assert.IsTrue(changed.Changes.Any(static c => c.Name.EndsWith("Health", StringComparison.Ordinal) && c.Before == "100" && c.After == "25"));
        Assert.IsTrue(changed.Changes.Any(static c => c.Name.EndsWith("Tier", StringComparison.Ordinal) && c.Status == "added" && c.After == "3"));
    }

    /// <summary>Verifies SSE /api/events pushes updated scope EntCount when Ents allocate or dispose without scope changes.</summary>
    [TestMethod]
    public async Task EventsStreamPushesLiveScopeEntCountChanges()
    {
        using var workspace = TempWorkspace.Create("alvor-bridge-entcount");
        var injector = new Injector();
        var root = injector.Scope<BridgeTestRootScope>();
        var graph = new InjectorScopeGraph(root, "EntCountDemo");
        using var arena = new EntArena();
        root.Add(arena);

        using var host = new BridgeHost(graph, new("EntCountDemo", 0, workspace.Root));
        var session = host.Start();
        using var http = new HttpClient { BaseAddress = new(session.Url) };
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));

        using var sseResp = await http.GetAsync("/api/events", HttpCompletionOption.ResponseHeadersRead, cts.Token);
        await using var stream = await sseResp.Content.ReadAsStreamAsync(cts.Token);
        using var reader = new StreamReader(stream, Encoding.UTF8);

        var (ev0, data0) = await ReadSseAsync(reader, cts.Token);
        Assert.AreEqual("scopes", ev0);
        var initial = JsonSerializer.Deserialize<BridgeScopeGraph>(data0, JsonOptions)!;
        Assert.AreEqual(0, initial.Nodes[0].EntCount);

        var (evTl, _) = await ReadSseAsync(reader, cts.Token);
        Assert.AreEqual("timeline", evTl);

        /* Allocate two Ents without adding any new services or scopes */
        var a = arena.Alloc();
        var b = arena.Alloc();

        var (ev1, data1) = await ReadSseAsync(reader, cts.Token);
        Assert.AreEqual("scopes", ev1);
        var afterAlloc = JsonSerializer.Deserialize<BridgeScopeGraph>(data1, JsonOptions)!;
        Assert.AreEqual(2, afterAlloc.Nodes[0].EntCount);

        /* Dispose one Ent and verify EntCount drops to 1 */
        b.Dispose();

        var (ev2, data2) = await ReadSseAsync(reader, cts.Token);
        Assert.AreEqual("scopes", ev2);
        var afterDispose = JsonSerializer.Deserialize<BridgeScopeGraph>(data2, JsonOptions)!;
        Assert.AreEqual(1, afterDispose.Nodes[0].EntCount);
        a.Dispose();
    }

    private static async Task RunPumpLoopAsync(BridgeFramePump pump, CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            pump.Drain();

            try { await Task.Delay(5, token); }
            catch (OperationCanceledException) { break; }
        }
    }

    private static async Task<T> GetJsonAsync<T>(HttpClient http, string path)
    {
        using var response = await http.GetAsync(path);
        var body = await response.Content.ReadAsStringAsync();
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, $"GET {path} failed: {body}");
        return JsonSerializer.Deserialize<T>(body, JsonOptions)!;
    }

    private static async Task<string> PostOkAsync(HttpClient http, string path, string token, string json)
    {
        using var response = await SendAuthedAsync(http, HttpMethod.Post, path, token, json);
        var body = await response.Content.ReadAsStringAsync();
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, $"POST {path} failed: {body}");
        return body;
    }

    private static Task<HttpResponseMessage> SendAuthedAsync(
        HttpClient http, HttpMethod method, string path, string token, string json)
    {
        var req = new HttpRequestMessage(method, path)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };
        req.Headers.Add("X-Bridge-Token", token);
        return http.SendAsync(req);
    }

    private static async Task<(string Event, string Data)> ReadSseAsync(StreamReader reader, CancellationToken token)
    {
        var eventName = "";
        var data = "";

        while (true)
        {
            var line = await reader.ReadLineAsync(token);

            if (line == null)
                throw new EndOfStreamException("SSE stream ended.");

            if (line.Length == 0)
            {
                if (eventName.Length > 0)
                    return (eventName, data);

                continue;
            }

            if (line.StartsWith("event: ", StringComparison.Ordinal))
                eventName = line[7..];
            else if (line.StartsWith("data: ", StringComparison.Ordinal))
                data = line[6..];
        }
    }

    private class TestMutationHook : IBridgeEntMutationHook
    {
        public List<string> Events { get; } = [];
        public void OnEntMutated(InjectorScope scope, Ent ent, string componentName) => Events.Add(componentName);
    }

    private class TestClockControl : IBridgeClockControl
    {
        private bool paused;
        private float scale = 1f;
        private long ticks;

        public BridgeClockState ReadState() => new(true, paused, scale, ticks, ticks / 30.0);

        public BridgeClockState Apply(BridgeClockCommand command)
        {
            if (command.Paused.HasValue) paused = command.Paused.Value;
            if (command.TimeScale.HasValue) scale = command.TimeScale.Value;
            if (command.StepTicks.HasValue) ticks += command.StepTicks.Value;
            return ReadState();
        }
    }

    private class TestGpuInspector : IBridgeGpuInspector
    {
        public bool HasGpu(InjectorScope scope) => true;

        public void CollectLayers(InjectorScope scope, List<BridgeGpuLayerInfo> layers) =>
            layers.Add(new("WorldGl", "AppGl", 12, 4, 2, 1, 0, 0, 0, 0, 0, 0, 0, 0, 19));
    }

    private class TestPerfProvider : IBridgePerfProvider
    {
        public void CollectExtra(Dictionary<string, object?> extra) => extra["drawCalls"] = 128;
    }

    private class TestSectionProvider : IBridgeSectionProvider
    {
        public void CollectSections(InjectorScope scope, List<BridgeSectionInfo> sections) =>
            sections.Add(new("scripts", "Scripts", "kv"));

        public bool TryInspect(InjectorScope scope, long scopeId, string sectionName, out BridgeSectionData data)
        {
            if (sectionName == "scripts")
            {
                data = new(scopeId, "scripts", "Scripts", "kv", new Dictionary<string, object?> { ["Clock"] = 42 });
                return true;
            }

            data = null!;
            return false;
        }
    }
}
