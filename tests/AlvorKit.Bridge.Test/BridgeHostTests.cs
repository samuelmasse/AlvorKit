namespace AlvorKit;

/// <summary>Behavioral tests for AlvorKit.Bridge HTTP/SSE scope inspection and BridgeSetup integration.</summary>
[TestClass]
public class BridgeHostTests
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    /// <summary>Verifies that starting and disposing a host creates and cleans up its discovery manifest.</summary>
    [TestMethod]
    public void StartAndDisposeManageDiscoveryManifest()
    {
        using var workspace = TempWorkspace.Create("alvor-bridge-test");
        var injector = new Injector();
        var root = injector.Scope<BridgeTestRootScope>();
        var graph = new InjectorScopeGraph(root, "BridgeTest");
        var discovery = new BridgeDiscovery(workspace.Root);

        BridgeSessionManifest started;

        using (var host = new BridgeHost(graph, new("BridgeTest", 0, workspace.Root)))
        {
            started = host.Start();
            Assert.IsTrue(started.Port > 0);
            Assert.IsTrue(File.Exists(started.ManifestPath));

            var listed = discovery.List();
            Assert.AreEqual(1, listed.Length);
            Assert.AreEqual(started.SessionId, listed[0].SessionId);
            Assert.AreEqual(started.Url, discovery.Find("BridgeTest").Url);
        }

        Assert.IsFalse(File.Exists(started.ManifestPath));
        Assert.AreEqual(0, discovery.List().Length);
    }

    /// <summary>Verifies that /api/scopes reflects live scope creation, relabeling, teardown, and ended filtering.</summary>
    [TestMethod]
    public async Task ScopesEndpointReflectsLiveCreationLabelingAndTeardown()
    {
        using var workspace = TempWorkspace.Create("alvor-bridge-test");
        var injector = new Injector();
        var root = injector.Scope<BridgeTestRootScope>();
        var graph = new InjectorScopeGraph(root, "Demo");

        using var host = new BridgeHost(graph, new("Demo", 0, workspace.Root));
        var session = host.Start();
        using var http = new HttpClient { BaseAddress = new(session.Url) };

        var initial = await GetScopesAsync(http, "/api/scopes");
        Assert.AreEqual(1, initial.Nodes.Length);
        Assert.AreEqual("Demo", initial.Nodes[0].Label);

        var child = graph.Scope<BridgeTestChildScope>(root, "world-a10");
        var withChild = await GetScopesAsync(http, "/api/scopes");
        Assert.AreEqual(2, withChild.Nodes.Length);
        Assert.IsTrue(withChild.Revision > initial.Revision);
        Assert.AreEqual("world-a10", withChild.Nodes[1].Label);
        Assert.AreEqual("Active", withChild.Nodes[1].Lifecycle);

        graph.Label(child, "world-a30");
        var relabeled = await GetScopesAsync(http, "/api/scopes");
        Assert.AreEqual("world-a30", relabeled.Nodes[1].Label);

        graph.End(child);
        var activeOnly = await GetScopesAsync(http, "/api/scopes");
        Assert.AreEqual(1, activeOnly.Nodes.Length);

        var withEnded = await GetScopesAsync(http, "/api/scopes?ended=true");
        Assert.AreEqual(2, withEnded.Nodes.Length);
        Assert.AreEqual("Ended", withEnded.Nodes[1].Lifecycle);
    }

    /// <summary>Verifies that /api/events pushes an SSE scope snapshot immediately when the scope graph changes.</summary>
    [TestMethod]
    public async Task EventsEndpointStreamsLiveScopeChanges()
    {
        using var workspace = TempWorkspace.Create("alvor-bridge-test");
        var injector = new Injector();
        var root = injector.Scope<BridgeTestRootScope>();
        var graph = new InjectorScopeGraph(root, "StreamDemo");

        using var host = new BridgeHost(graph, new("StreamDemo", 0, workspace.Root));
        var session = host.Start();
        using var http = new HttpClient { BaseAddress = new(session.Url) };
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));

        using var response = await http.GetAsync("/api/events", HttpCompletionOption.ResponseHeadersRead, cts.Token);
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        Assert.AreEqual("text/event-stream", response.Content.Headers.ContentType?.MediaType);

        await using var body = await response.Content.ReadAsStreamAsync(cts.Token);
        using var reader = new StreamReader(body, Encoding.UTF8);

        var first = await ReadSseEventAsync<BridgeScopeGraph>(reader, "scopes", cts.Token);
        Assert.AreEqual(1, first.Nodes.Length);
        var initialTimeline = await ReadSseEventAsync<BridgeScopeEventPage>(reader, "timeline", cts.Token);
        Assert.AreEqual(0, initialTimeline.Events.Length);

        var child = graph.Scope<BridgeTestChildScope>(root, "live-child");
        var createdBatch = await ReadSseEventAsync<BridgeScopeEvent[]>(reader, "scopeEvent", cts.Token);
        Assert.AreEqual(1, createdBatch.Length);
        Assert.AreEqual("Created", createdBatch[0].Kind);
        Assert.AreEqual("live-child", createdBatch[0].Label);

        var second = await ReadSseEventAsync<BridgeScopeGraph>(reader, "scopes", cts.Token);
        Assert.AreEqual(2, second.Nodes.Length);
        Assert.IsTrue(second.Revision > first.Revision);
        Assert.AreEqual("live-child", second.Nodes[1].Label);

        graph.End(child);
        var endEvents = new List<BridgeScopeEvent>();
        BridgeScopeGraph? third = null;

        while (third == null || third.Nodes.Length != 1 || endEvents.All(static x => x.Kind != "Ended"))
        {
            var (eventName, payload) = await ReadRawSseEventAsync(reader, cts.Token);

            if (eventName == "scopeEvent")
                endEvents.AddRange(JsonSerializer.Deserialize<BridgeScopeEvent[]>(payload, JsonOptions)!);
            else if (eventName == "scopes")
                third = JsonSerializer.Deserialize<BridgeScopeGraph>(payload, JsonOptions);
        }

        Assert.AreEqual(1, third.Nodes.Length);
        Assert.IsTrue(third.Revision > second.Revision);
        Assert.IsTrue(endEvents.Any(static x => x.Kind == "Ending"));
        Assert.IsTrue(endEvents.Any(static x => x.Kind == "Ended" && x.DurationMs != null));
    }

    /// <summary>Verifies /api/timeline returns ordered scope transitions with durations and supports ?since= cursors.</summary>
    [TestMethod]
    public async Task TimelineEndpointRecordsTransitionsDurationsAndSinceCursor()
    {
        using var workspace = TempWorkspace.Create("alvor-bridge-timeline");
        var injector = new Injector();
        var root = injector.Scope<BridgeTestRootScope>();
        var graph = new InjectorScopeGraph(root, "TimelineDemo");

        using var host = new BridgeHost(graph, new("TimelineDemo", 0, workspace.Root));
        var session = host.Start();
        using var http = new HttpClient { BaseAddress = new(session.Url) };

        var empty = await GetTimelineAsync(http, "/api/timeline");
        Assert.AreEqual(0, empty.LatestSequence);
        Assert.AreEqual(0, empty.Events.Length);

        var child = graph.Scope<BridgeTestChildScope>(root, "a10");
        graph.Label(child, "a30");
        graph.End(child);

        var full = await GetTimelineAsync(http, "/api/timeline");
        Assert.AreEqual(4, full.LatestSequence);
        Assert.AreEqual(1, full.OldestSequence);
        Assert.AreEqual(4, full.Events.Length);
        Assert.AreEqual("Created", full.Events[0].Kind);
        Assert.AreEqual("Labeled", full.Events[1].Kind);
        Assert.AreEqual("Ending", full.Events[2].Kind);
        Assert.AreEqual("Ended", full.Events[3].Kind);
        Assert.IsNotNull(full.Events[3].DurationMs);
        Assert.IsTrue(full.Events[3].DurationMs >= 0);

        var afterTwo = await GetTimelineAsync(http, "/api/timeline?foo=bar&since=2");
        Assert.AreEqual(2, afterTwo.Events.Length);
        Assert.AreEqual(3, afterTwo.Events[0].Sequence);
        Assert.AreEqual(4, afterTwo.Events[1].Sequence);

        var atLatest = await GetTimelineAsync(http, "/api/timeline?since=4");
        Assert.AreEqual(0, atLatest.Events.Length);

        var invalidSince = await GetTimelineAsync(http, "/api/timeline?since=abc");
        Assert.AreEqual(4, invalidSince.Events.Length);
    }

    /// <summary>Verifies BridgeScopeLog ring eviction, capacity validation, and wait timeout behavior.</summary>
    [TestMethod]
    public async Task ScopeLogRingBufferEvictsOldestEntriesAndValidatesCapacity()
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new BridgeScopeLog(0));

        var log = new BridgeScopeLog(3);
        var injector = new Injector();
        var root = injector.Scope<BridgeTestRootScope>();
        var graph = new InjectorScopeGraph(root, "Ring");
        log.SeedActive(graph.Snapshot());
        graph.Changed += log.Record;

        Assert.IsFalse(await log.WaitForChangeAsync(0, 15, CancellationToken.None));

        for (var i = 0; i < 5; i++)
            graph.Label(root, $"label-{i}");

        Assert.IsTrue(await log.WaitForChangeAsync(0, 15, CancellationToken.None));

        var page = log.SnapshotSince(0, false);
        Assert.AreEqual(5, page.LatestSequence);
        Assert.AreEqual(3, page.OldestSequence);
        Assert.AreEqual(3, page.Capacity);
        Assert.AreEqual(3, page.Events.Length);
        Assert.AreEqual("label-2", page.Events[0].Label);
        Assert.AreEqual("label-4", page.Events[2].Label);

        graph.End(root);
        var ended = log.SnapshotSince(5, false);
        Assert.IsTrue(ended.Events.Any(static x => x.Kind == "Ended" && x.DurationMs != null));
    }

    /// <summary>Verifies /api/scopes/{id}/services returns roles, aliases, cross-scope deps, and handles ended or missing ids.</summary>
    [TestMethod]
    public async Task ScopeServicesEndpointInspectsRolesAliasesDependenciesAndServiceEvents()
    {
        using var workspace = TempWorkspace.Create("alvor-bridge-services");
        using var rootHost = RootHost.Start();
        var graph = rootHost.Root.Get<InjectorScopeGraph>();

        using var host = new BridgeHost(graph, new("ServicesDemo", 0, workspace.Root));
        var session = host.Start();
        using var http = new HttpClient { BaseAddress = new(session.Url) };

        var testRoot = graph.Scope<BridgeTestRootScope>(rootHost.Root, "root-svc");
        var rootService = new BridgeTestRootService();
        testRoot.Add<IBridgeTestService>(rootService);

        var child = graph.Scope<BridgeTestChildScope>(testRoot, "world-svc");
        var childService = child.Get<BridgeTestChildService>();
        Assert.AreSame(rootService, childService.RootService);

        using var ecsContext = new EntIdxContext();
        var bag = new EntIdxBag<BridgeTestMarker>();
        var gatedBag = new EntIdxGatedBag<BridgeTestMarker, BridgeTestGate>();
        ecsContext.AddBag(bag);
        ecsContext.AddGatedBag(gatedBag);
        using var ecsArena = new EntIdxArena(ecsContext);
        using var ent = ecsArena.Alloc();
        ent.Set<bool, BridgeTestMarker>(true);

        child.Add(ecsContext);
        child.Add(ecsArena);
        child.Add(bag);
        child.Add(gatedBag);

        var rootState = rootHost.Root.Get<RootState>();
        rootHost.Root.Get<RootScripts>();
        Assert.IsNotNull(rootState);

        var scopes = await GetScopesAsync(http, "/api/scopes");
        var childId = graph.GetId(child).Value;
        var testRootId = graph.GetId(testRoot).Value;
        var rootId = graph.GetId(rootHost.Root).Value;
        Assert.IsTrue(scopes.Nodes.Single(x => x.Id == childId).ServiceCount >= 5);

        var rootServices = await GetServicesAsync(http, $"/api/scopes/{rootId}/services");
        Assert.IsTrue(rootServices.Services.Any(static x => x.Role == "State" && x.ImplementationType.EndsWith("RootState", StringComparison.Ordinal)));
        Assert.IsTrue(rootServices.Services.Any(static x => x.Role == "State" && x.ImplementationType.EndsWith("RootScripts", StringComparison.Ordinal)));

        var testRootServices = await GetServicesAsync(http, $"/api/scopes/{testRootId}/services");
        var boundEntry = testRootServices.Services.Single(x => x.ImplementationType == typeof(BridgeTestRootService).FullName);
        CollectionAssert.Contains(boundEntry.Aliases, typeof(IBridgeTestService).FullName);

        var childServices = await GetServicesAsync(http, $"/api/scopes/{childId}/services");
        Assert.AreEqual("Active", childServices.Lifecycle);

        var depEntry = childServices.Services.Single(x => x.ImplementationType == typeof(BridgeTestChildService).FullName);
        Assert.AreEqual(2, depEntry.Dependencies.Length);
        Assert.AreEqual(testRootId, depEntry.Dependencies[0].OwnerScopeId);
        Assert.AreEqual(typeof(BridgeTestRootService).FullName, depEntry.Dependencies[0].ResolvedType);
        Assert.AreEqual(childId, depEntry.Dependencies[1].OwnerScopeId);

        Assert.IsTrue(childServices.Services.Any(static x => x.Role == "ECS Arena" && x.Summary == "1 Ents"));
        Assert.IsTrue(childServices.Services.Any(static x => x.Role == "ECS Context" && x.Summary == "Active"));
        Assert.IsTrue(childServices.Services.Any(static x => x.Role == "ECS Bag" && x.Summary == "1 Ents (BridgeTestMarker)"));
        Assert.IsTrue(childServices.Services.Any(static x => x.Role == "ECS Bag" && x.Summary == "0 Ents (BridgeTestMarker & BridgeTestGate)"));

        var scopeOnlyTimeline = await GetTimelineAsync(http, "/api/timeline");
        Assert.IsTrue(scopeOnlyTimeline.Events.All(static x => x.Category == "Scope"));

        var fullTimeline = await GetTimelineAsync(http, "/api/timeline?services=true");
        Assert.IsTrue(fullTimeline.Events.Any(x => x.Category == "Service" && x.Kind == "Resolved" && x.ServiceType == typeof(BridgeTestChildService).FullName));

        graph.End(child);
        var endedServices = await GetServicesAsync(http, $"/api/scopes/{childId}/services");
        Assert.AreEqual("Ended", endedServices.Lifecycle);
        Assert.AreEqual(0, endedServices.Count);

        using var missingResponse = await http.GetAsync("/api/scopes/999999/services");
        Assert.AreEqual(HttpStatusCode.NotFound, missingResponse.StatusCode);

        using var invalidIdResponse = await http.GetAsync("/api/scopes/notanumber/services");
        Assert.AreEqual(HttpStatusCode.NotFound, invalidIdResponse.StatusCode);
    }

    /// <summary>Verifies that the root page serves HTML and /api/session omits the private capability token.</summary>
    [TestMethod]
    public async Task UiAndSessionEndpointsServeExpectedPayloads()
    {
        using var workspace = TempWorkspace.Create("alvor-bridge-test");
        var injector = new Injector();
        var root = injector.Scope<BridgeTestRootScope>();
        var graph = new InjectorScopeGraph(root, "UiDemo");

        using var host = new BridgeHost(graph, new("UiDemo", 0, workspace.Root));
        var session = host.Start();
        using var http = new HttpClient { BaseAddress = new(session.Url) };

        var html = await http.GetStringAsync("/");
        StringAssert.Contains(html, "AlvorBridge");
        StringAssert.Contains(html, "/api/events");

        var sessionJson = await http.GetStringAsync("/api/session");
        Assert.IsFalse(sessionJson.Contains(session.Token, StringComparison.Ordinal));

        var summary = JsonSerializer.Deserialize<BridgeSessionSummary>(sessionJson, JsonOptions);
        Assert.IsNotNull(summary);
        Assert.AreEqual("UiDemo", summary.Name);
        Assert.AreEqual(session.Port, summary.Port);
        Assert.AreEqual(session.SessionId, summary.SessionId);
    }

    /// <summary>Verifies that non-loopback hosts, cross-site fetches, non-GET methods, and unknown paths are rejected.</summary>
    [TestMethod]
    public async Task SecurityGuardRejectsUntrustedHostOriginAndMethods()
    {
        using var workspace = TempWorkspace.Create("alvor-bridge-test");
        var injector = new Injector();
        var root = injector.Scope<BridgeTestRootScope>();
        var graph = new InjectorScopeGraph(root, "SecDemo");

        using var host = new BridgeHost(graph, new("SecDemo", 0, workspace.Root));
        var session = host.Start();
        using var http = new HttpClient { BaseAddress = new(session.Url) };

        var badHostStatus = await SendRawRequestStatusAsync(session.Port, "GET /api/scopes HTTP/1.1\r\nHost: evil.example\r\n\r\n");
        Assert.AreEqual(403, badHostStatus);

        using var crossSite = new HttpRequestMessage(HttpMethod.Get, "/api/scopes");
        crossSite.Headers.Add("Sec-Fetch-Site", "cross-site");
        using var crossSiteResponse = await http.SendAsync(crossSite);
        Assert.AreEqual(HttpStatusCode.Forbidden, crossSiteResponse.StatusCode);

        using var postResponse = await http.PostAsync("/api/scopes", new StringContent("{}"));
        Assert.AreEqual(HttpStatusCode.Unauthorized, postResponse.StatusCode);

        using var putResponse = await http.PutAsync("/api/scopes", new StringContent("{}"));
        Assert.AreEqual(HttpStatusCode.MethodNotAllowed, putResponse.StatusCode);

        using var missingResponse = await http.GetAsync("/api/unknown");
        Assert.AreEqual(HttpStatusCode.NotFound, missingResponse.StatusCode);
    }

    /// <summary>Verifies that BridgeSetup starts the bridge on a RootHost and disposes it when unloaded.</summary>
    [TestMethod]
    public async Task BridgeSetupAttachesToRootHostAndCleansUpOnUnload()
    {
        using var workspace = TempWorkspace.Create("alvor-bridge-setup");
        using var rootHost = RootHost.Start();
        var setup = new BridgeSetup(new BridgeHostOptions("RootHostGame", 0, workspace.Root));
        setup.Apply(rootHost.Root);

        var bridge = rootHost.Root.Get<BridgeHost>();
        var session = bridge.Session;
        using var http = new HttpClient { BaseAddress = new(session.Url) };

        var scopes = await GetScopesAsync(http, "/api/scopes");
        Assert.AreEqual(1, scopes.Nodes.Length);
        Assert.AreEqual("RootHostGame", scopes.Nodes[0].Label);

        var scripts = rootHost.Root.Get<RootScripts>();
        var script = rootHost.Root.Get<RootBridgeScript>();
        script.Frame(0.016);
        scripts.Remove(script);

        Assert.IsFalse(File.Exists(session.ManifestPath));
    }

    /// <summary>Verifies sequential port range claiming skips busy ports while exact ports fail fast.</summary>
    [TestMethod]
    public void PortRangeIncrementsWhenStartPortIsOccupied()
    {
        using var workspace = TempWorkspace.Create("alvor-bridge-ports");
        var injector = new Injector();
        var root = injector.Scope<BridgeTestRootScope>();
        var graph = new InjectorScopeGraph(root, "PortRange");

        var basePort = FindFreeConsecutivePorts(2);

        using var first = new BridgeHost(graph, new("First", basePort, 2, workspace.Root));
        var firstSession = first.Start();
        Assert.AreEqual(basePort, firstSession.Port);

        using var second = new BridgeHost(graph, new("Second", basePort, 2, workspace.Root));
        var secondSession = second.Start();
        Assert.AreEqual(basePort + 1, secondSession.Port);

        using var exactConflict = new BridgeHost(graph, new("Exact", basePort, workspace.Root));
        Assert.ThrowsExactly<SocketException>(() => exactConflict.Start());

        using var exhausted = new BridgeHost(graph, new("Exhausted", basePort, 2, workspace.Root));
        Assert.ThrowsExactly<IOException>(() => exhausted.Start());
    }

    /// <summary>Verifies option validation, lifecycle guards, and convenience constructors on host and setup.</summary>
    [TestMethod]
    public void OptionsValidationAndHostLifecycleGuardsBehaveAsExpected()
    {
        using var workspace = TempWorkspace.Create("alvor-bridge-guards");
        var injector = new Injector();
        var root = injector.Scope<BridgeTestRootScope>();
        var graph = new InjectorScopeGraph(root, "Guards");

        var defaultOpts = new BridgeHostOptions("DefaultGame");
        Assert.AreEqual(BridgeHostOptions.DefaultStartPort, defaultOpts.Port);
        Assert.AreEqual(BridgeHostOptions.DefaultPortCount, defaultOpts.PortCount);

        var singleOpts = new BridgeHostOptions("SingleGame", 29000);
        Assert.AreEqual(29000, singleOpts.Port);
        Assert.AreEqual(1, singleOpts.PortCount);

        var defaultSetup = new BridgeSetup("NamedGame");
        var portSetup = new BridgeSetup("PortGame", 0);
        Assert.IsNotNull(defaultSetup);
        Assert.IsNotNull(portSetup);

        Assert.ThrowsExactly<ArgumentException>(() => new BridgeHost(graph, new(" ", 0, workspace.Root)).Start());
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new BridgeHost(graph, new("Bad", -1, workspace.Root)).Start());
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new BridgeHost(graph, new("Bad", 70000, workspace.Root)).Start());
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new BridgeHost(graph, new("Bad", 1000, 0, workspace.Root)).Start());
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new BridgeHost(graph, new("Bad", 0, 2, workspace.Root)).Start());
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new BridgeHost(graph, new("Bad", 65530, 10, workspace.Root)).Start());
        Assert.ThrowsExactly<ArgumentException>(() => new BridgeHost(graph, new("Bad", 0, "")).Start());

        var host = new BridgeHost(graph, new("Life", 0, workspace.Root));
        Assert.ThrowsExactly<InvalidOperationException>(() => host.Session.ToString());

        var started = host.Start();
        Assert.AreEqual(started.SessionId, host.Session.SessionId);
        Assert.ThrowsExactly<InvalidOperationException>(() => host.Start());

        host.Dispose();
        host.Dispose();
        Assert.ThrowsExactly<ObjectDisposedException>(() => host.Start());
    }

    /// <summary>Verifies discovery handles missing directories, corrupt manifests, dead processes, and missing selectors.</summary>
    [TestMethod]
    public void DiscoveryFiltersInvalidManifestsAndDeadProcesses()
    {
        using var workspace = TempWorkspace.Create("alvor-bridge-disc");
        var defaultDiscovery = new BridgeDiscovery();
        Assert.AreEqual(BridgeDiscovery.DefaultDirectory, defaultDiscovery.Directory);

        var missingDiscovery = new BridgeDiscovery(Path.Join(workspace.Root, "missing"));
        Assert.AreEqual(0, missingDiscovery.List().Length);
        Assert.ThrowsExactly<InvalidOperationException>(() => missingDiscovery.Find("anything"));

        workspace.Write("corrupt.json", "{ not json");
        var deadManifest = new BridgeSessionManifest(
            BridgeHost.ProtocolVersion,
            "dead123",
            "DeadApp",
            int.MaxValue,
            27750,
            "http://127.0.0.1:27750",
            "tok",
            DateTimeOffset.UtcNow,
            workspace.PathFor("dead.json"));
        File.WriteAllText(deadManifest.ManifestPath, JsonSerializer.Serialize(deadManifest, BridgeJson.Manifest));

        var discovery = new BridgeDiscovery(workspace.Root);
        Assert.AreEqual(0, discovery.List().Length);

        var injector = new Injector();
        var root = injector.Scope<BridgeTestRootScope>();
        var graph = new InjectorScopeGraph(root, "LiveApp");

        using var host = new BridgeHost(graph, new("LiveApp", 0, workspace.Root));
        var live = host.Start();
        Assert.AreEqual(live.SessionId, discovery.Find(live.SessionId).SessionId);
        Assert.ThrowsExactly<InvalidOperationException>(() => discovery.Find("NoSuchApp"));
    }

    /// <summary>Verifies origin checks, localhost host headers, query flags, malformed requests, and SSE pings.</summary>
    [TestMethod]
    public async Task HttpEdgeCasesOriginChecksQueryFlagsAndSsePingWork()
    {
        using var workspace = TempWorkspace.Create("alvor-bridge-http");
        var injector = new Injector();
        var root = injector.Scope<BridgeTestRootScope>();
        var graph = new InjectorScopeGraph(root, "HttpEdge");
        var child = graph.Scope<BridgeTestChildScope>(root, "temp");
        graph.End(child);

        using var host = new BridgeHost(graph, new("HttpEdge", 0, workspace.Root));
        var session = host.Start();
        using var http = new HttpClient { BaseAddress = new(session.Url) };

        Assert.AreEqual(2, (await GetScopesAsync(http, "/api/scopes?ended")).Nodes.Length);
        Assert.AreEqual(2, (await GetScopesAsync(http, "/api/scopes?other=1&ended=1")).Nodes.Length);
        Assert.AreEqual(1, (await GetScopesAsync(http, "/api/scopes?other&ended=false")).Nodes.Length);

        var indexHtml = await http.GetStringAsync("/index.html");
        StringAssert.Contains(indexHtml, "AlvorBridge");

        var localhostStatus = await SendRawRequestStatusAsync(
            session.Port,
            $"GET /api/scopes HTTP/1.1\r\nHost: localhost:{session.Port}\r\nOrigin: http://localhost:{session.Port}\r\nNoColonLine\r\n\r\n");
        Assert.AreEqual(200, localhostStatus);

        var badOriginStatus = await SendRawRequestStatusAsync(
            session.Port,
            $"GET /api/scopes HTTP/1.1\r\nHost: 127.0.0.1:{session.Port}\r\nOrigin: http://evil.example\r\n\r\n");
        Assert.AreEqual(403, badOriginStatus);

        var malformedStatus = await SendRawRequestStatusAsync(session.Port, "BADLINE\r\n\r\n");
        Assert.AreEqual(0, malformedStatus);

        var emptyStatus = await SendRawRequestStatusAsync(session.Port, "");
        Assert.AreEqual(0, emptyStatus);

        var oversizedStatus = await SendRawRequestStatusAsync(session.Port, new string('A', 20_000));
        Assert.AreEqual(0, oversizedStatus);

        using var pingBuffer = new MemoryStream();
        await BridgeHttp.WriteSsePingAsync(pingBuffer, CancellationToken.None);
        Assert.AreEqual(": ping\n\n", Encoding.UTF8.GetString(pingBuffer.ToArray()));
    }

    private static int FindFreeConsecutivePorts(int count)
    {
        for (var start = 39100; start < 40000; start += count)
        {
            var claimed = new List<TcpListener>(count);

            try
            {
                for (var offset = 0; offset < count; offset++)
                {
                    var probe = new TcpListener(IPAddress.Loopback, start + offset);
                    probe.Start();
                    claimed.Add(probe);
                }

                return start;
            }
            catch (SocketException)
            {
            }
            finally
            {
                foreach (var probe in claimed)
                    probe.Stop();
            }
        }

        throw new InvalidOperationException("Could not find free consecutive loopback ports for test.");
    }

    private static async Task<BridgeScopeGraph> GetScopesAsync(HttpClient http, string path)
    {
        var json = await http.GetStringAsync(path);
        return JsonSerializer.Deserialize<BridgeScopeGraph>(json, JsonOptions)
            ?? throw new InvalidOperationException("Null scope graph response.");
    }

    private static async Task<BridgeScopeEventPage> GetTimelineAsync(HttpClient http, string path)
    {
        var json = await http.GetStringAsync(path);
        return JsonSerializer.Deserialize<BridgeScopeEventPage>(json, JsonOptions)
            ?? throw new InvalidOperationException("Null timeline response.");
    }

    private static async Task<BridgeScopeServices> GetServicesAsync(HttpClient http, string path)
    {
        var json = await http.GetStringAsync(path);
        return JsonSerializer.Deserialize<BridgeScopeServices>(json, JsonOptions)
            ?? throw new InvalidOperationException("Null scope services response.");
    }

    private static async Task<T> ReadSseEventAsync<T>(
        StreamReader reader,
        string expectedEvent,
        CancellationToken cancellationToken)
    {
        while (true)
        {
            var (eventName, data) = await ReadRawSseEventAsync(reader, cancellationToken);

            if (eventName != expectedEvent)
                continue;

            return JsonSerializer.Deserialize<T>(data, JsonOptions)
                ?? throw new InvalidOperationException($"Null SSE payload for '{expectedEvent}'.");
        }
    }

    private static async Task<(string EventName, string Data)> ReadRawSseEventAsync(
        StreamReader reader,
        CancellationToken cancellationToken)
    {
        string? eventName = null;
        string? data = null;

        while (true)
        {
            var line = await reader.ReadLineAsync(cancellationToken)
                ?? throw new EndOfStreamException("SSE stream ended before event completed.");

            if (line.Length == 0)
            {
                if (eventName != null && data != null)
                    return (eventName, data);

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

    private static async Task<int> SendRawRequestStatusAsync(int port, string rawRequest)
    {
        using var client = new TcpClient();
        await client.ConnectAsync(IPAddress.Loopback, port);
        await using var stream = client.GetStream();
        try
        {
            await stream.WriteAsync(Encoding.ASCII.GetBytes(rawRequest));
            await stream.FlushAsync();
            client.Client.Shutdown(SocketShutdown.Send);

            using var reader = new StreamReader(stream, Encoding.ASCII);
            var statusLine = await reader.ReadLineAsync() ?? "";
            var parts = statusLine.Split(' ');
            return parts.Length >= 2 && int.TryParse(parts[1], out var code) ? code : 0;
        }
        catch (IOException)
        {
            return 0;
        }
    }
}
