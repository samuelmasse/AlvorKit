namespace AlvorKit;

/// <summary>Tests AlvorSense global discovery manifests, live-events wiring, dead-PID pruning, and send batch recording.</summary>
[TestClass]
public class AlvorSenseDiscoveryTest
{
    /// <summary>Verifies target start info injects ALVORSENSE_SESSION_ID and ALVORSENSE_EVENTS_LOG.</summary>
    [TestMethod]
    public void Target_CreateStartInfo_InjectsSessionIdAndEventsLogEnvironment()
    {
        using var workspace = TempWorkspace.Create();
        var sessionDir = workspace.PathFor("sessions", "menu-demo");
        var explicitLog = workspace.PathFor("custom", "live-events.jsonl");
        var manifest = new AlvorSenseSessionManifest(
            "menu-demo",
            "game.csproj",
            workspace.Root,
            new Dictionary<string, string>
            {
                [AlvorSenseEnvironment.SessionIdVariable] = "spoofed",
                [AlvorSenseEnvironment.EventsLogVariable] = "spoofed.jsonl"
            })
        {
            EventsLogPath = explicitLog
        };

        var start = AlvorSenseTarget.CreateStartInfo(manifest, sessionDir);

        Assert.AreEqual("menu-demo", start.Environment[AlvorSenseEnvironment.SessionIdVariable]);
        Assert.AreEqual(Path.GetFullPath(explicitLog), start.Environment[AlvorSenseEnvironment.EventsLogVariable]);

        var fallbackManifest = manifest with { EventsLogPath = null };
        var fallbackStart = AlvorSenseTarget.CreateStartInfo(fallbackManifest, sessionDir);

        Assert.AreEqual("menu-demo", fallbackStart.Environment[AlvorSenseEnvironment.SessionIdVariable]);
        Assert.AreEqual(
            Path.GetFullPath(AlvorSensePaths.LiveEvents(sessionDir)),
            fallbackStart.Environment[AlvorSenseEnvironment.EventsLogVariable]);
    }

    /// <summary>Verifies discovery manifest creation, schema fields, screenshot updates, and removal in a temp directory.</summary>
    [TestMethod]
    public void DiscoveryStore_SaveUpdateAndRemove_RoundTripsAllExpectedFields()
    {
        using var workspace = TempWorkspace.Create();
        var discoveryRoot = workspace.PathFor("localappdata", "AlvorKit", "AlvorSense");
        var repoRoot = workspace.PathFor("repo");
        var workdir = Path.Combine(repoRoot, "sub", "dir");
        Directory.CreateDirectory(Path.Combine(repoRoot, ".git"));
        Directory.CreateDirectory(workdir);
        var sessionDir = workspace.PathFor("sessions", "wb-1");
        var eventsLogPath = AlvorSensePaths.LiveEvents(sessionDir);
        var sessionManifest = new AlvorSenseSessionManifest("wb-1", "src/Shroom/Shroom.csproj", workdir, [])
        {
            EventsLogPath = eventsLogPath
        };
        var started = new DateTimeOffset(2027, 1, 2, 3, 4, 5, TimeSpan.Zero);

        var created = AlvorSenseDiscoveryStore.Create(sessionManifest, sessionDir, Environment.ProcessId, started);
        AlvorSenseDiscoveryStore.Save(discoveryRoot, created);

        var manifestPath = AlvorSensePaths.DiscoveryManifest(discoveryRoot, "wb-1");
        Assert.IsTrue(File.Exists(manifestPath));
        var rawJson = File.ReadAllText(manifestPath, Encoding.UTF8);
        StringAssert.Contains(rawJson, "\"sessionId\": \"wb-1\"");
        StringAssert.Contains(rawJson, "\"name\": \"Shroom\"");
        StringAssert.Contains(rawJson, "\"repoRoot\":");
        StringAssert.Contains(rawJson, "\"sessionDir\":");
        StringAssert.Contains(rawJson, "\"processId\":");
        StringAssert.Contains(rawJson, "\"startedUtc\":");
        StringAssert.Contains(rawJson, "\"eventsLogPath\":");
        Assert.IsFalse(rawJson.Contains("latestScreenshotPath", StringComparison.Ordinal));

        Assert.IsTrue(AlvorSenseDiscoveryStore.TryLoad(discoveryRoot, "wb-1", out var loaded));
        Assert.IsNotNull(loaded);
        Assert.AreEqual(Path.GetFullPath(repoRoot), loaded.RepoRoot);
        Assert.AreEqual(Path.GetFullPath(sessionDir), loaded.SessionDir);
        Assert.AreEqual(Path.GetFullPath(eventsLogPath), loaded.EventsLogPath);
        Assert.AreEqual(Environment.ProcessId, loaded.ProcessId);
        Assert.AreEqual(started, loaded.StartedUtc);
        Assert.IsNull(loaded.LatestScreenshotPath);

        var shotPath = workspace.PathFor("sessions", "wb-1", "01.png");
        Assert.IsTrue(AlvorSenseDiscoveryStore.TryUpdateLatestScreenshot(discoveryRoot, "wb-1", shotPath));
        Assert.IsTrue(AlvorSenseDiscoveryStore.TryLoad(discoveryRoot, "wb-1", out var updated));
        Assert.AreEqual(shotPath, updated!.LatestScreenshotPath);

        AlvorSenseDiscoveryStore.Remove(discoveryRoot, "wb-1");
        Assert.IsFalse(File.Exists(manifestPath));
        AlvorSenseDiscoveryStore.Remove(discoveryRoot, "wb-1");
    }

    /// <summary>Verifies ResolveName and ResolveRepoRoot handle projects, assemblies, editable projects, and non-git directories.</summary>
    [TestMethod]
    public void DiscoveryStore_ResolveNameAndRepoRoot_HandlesAllTargetShapes()
    {
        using var workspace = TempWorkspace.Create();
        var editable = new AlvorSenseSessionManifest("id-1", null, workspace.Root, [])
        {
            EditableProject = "demos/MenuDemo/MenuDemo.csproj"
        };
        var assembly = new AlvorSenseSessionManifest("id-2", null, workspace.Root, [])
        {
            Assembly = "bin/MyGame.dll"
        };
        var bare = new AlvorSenseSessionManifest("id-3", null, workspace.Root, []);

        Assert.AreEqual("MenuDemo", AlvorSenseDiscoveryStore.ResolveName(editable));
        Assert.AreEqual("MyGame", AlvorSenseDiscoveryStore.ResolveName(assembly));
        Assert.AreEqual("id-3", AlvorSenseDiscoveryStore.ResolveName(bare));
        Assert.AreEqual(Path.GetFullPath(workspace.Root), AlvorSenseDiscoveryStore.ResolveRepoRoot(workspace.Root));
    }

    /// <summary>Verifies PruneDead removes discovery manifests for exited PIDs while keeping live sessions.</summary>
    [TestMethod]
    public void DiscoveryStore_PruneDead_RemovesDeadPidsAndRetainsLivePids()
    {
        using var workspace = TempWorkspace.Create();
        var discoveryRoot = workspace.PathFor("discovery");
        var alive = new AlvorSenseDiscoveryManifest(
            "alive", "Game", workspace.Root, workspace.PathFor("alive"), Environment.ProcessId, DateTimeOffset.UtcNow, "a.jsonl", null);
        var dead = new AlvorSenseDiscoveryManifest(
            "dead", "Game", workspace.Root, workspace.PathFor("dead"), int.MaxValue, DateTimeOffset.UtcNow, "d.jsonl", null);
        AlvorSenseDiscoveryStore.Save(discoveryRoot, alive);
        AlvorSenseDiscoveryStore.Save(discoveryRoot, dead);

        var pruned = AlvorSenseDiscoveryStore.PruneDead(discoveryRoot);

        Assert.AreEqual(1, pruned);
        Assert.IsTrue(File.Exists(AlvorSensePaths.DiscoveryManifest(discoveryRoot, "alive")));
        Assert.IsFalse(File.Exists(AlvorSensePaths.DiscoveryManifest(discoveryRoot, "dead")));
    }

    /// <summary>Verifies list and status clean up dead-PID discovery manifests using an isolated temp discovery root.</summary>
    [TestMethod]
    public void SessionRegistry_ListAndGet_CleanUpDeadDiscoveryManifests()
    {
        using var workspace = TempWorkspace.Create();
        var discoveryRoot = workspace.PathFor("discovery");
        var previous = Directory.GetCurrentDirectory();

        try
        {
            Directory.SetCurrentDirectory(workspace.Root);
            var aliveDir = AlvorSensePaths.SessionDir("alive-sess");
            var deadDir = AlvorSensePaths.SessionDir("dead-sess");
            Directory.CreateDirectory(aliveDir);
            Directory.CreateDirectory(deadDir);
            AlvorSenseJson.Save(AlvorSensePaths.Ready(aliveDir), new { processId = Environment.ProcessId });
            AlvorSenseJson.Save(AlvorSensePaths.Ready(deadDir), new { processId = int.MaxValue });

            AlvorSenseDiscoveryStore.Save(discoveryRoot, new(
                "alive-sess",
                "Game",
                workspace.Root,
                Path.GetFullPath(aliveDir),
                Environment.ProcessId,
                DateTimeOffset.UtcNow,
                "a.jsonl",
                null));
            AlvorSenseDiscoveryStore.Save(discoveryRoot, new(
                "dead-sess",
                "Game",
                workspace.Root,
                Path.GetFullPath(deadDir),
                int.MaxValue,
                DateTimeOffset.UtcNow,
                "d.jsonl",
                null));
            AlvorSenseDiscoveryStore.Save(discoveryRoot, new(
                "orphan-dead",
                "Game",
                workspace.Root,
                workspace.PathFor("missing"),
                int.MaxValue,
                DateTimeOffset.UtcNow,
                "o.jsonl",
                null));

            var deadStatus = AlvorSenseSessionRegistry.Get("dead-sess", discoveryRoot);
            Assert.IsFalse(deadStatus.Ready);
            Assert.IsFalse(File.Exists(AlvorSensePaths.DiscoveryManifest(discoveryRoot, "dead-sess")));
            Assert.IsTrue(File.Exists(AlvorSensePaths.DiscoveryManifest(discoveryRoot, "alive-sess")));

            var listed = AlvorSenseSessionRegistry.List(discoveryRoot);
            Assert.AreEqual(2, listed.Length);
            Assert.IsFalse(File.Exists(AlvorSensePaths.DiscoveryManifest(discoveryRoot, "orphan-dead")));
            Assert.IsTrue(File.Exists(AlvorSensePaths.DiscoveryManifest(discoveryRoot, "alive-sess")));
        }
        finally
        {
            Directory.SetCurrentDirectory(previous);
        }
    }

    /// <summary>Verifies send recording updates latestScreenshotPath, logs a batch event, and removes manifest on process exit.</summary>
    [TestMethod]
    public void SendRecorder_Record_UpdatesDiscoveryScreenshotAppendsBatchEventAndKeepsSendJsonUnchanged()
    {
        using var workspace = TempWorkspace.Create();
        var discoveryRoot = workspace.PathFor("discovery");
        var sessionDir = workspace.PathFor("sessions", "s1");
        Directory.CreateDirectory(sessionDir);
        var eventsLog = AlvorSensePaths.LiveEvents(sessionDir);
        var sessionManifest = new AlvorSenseSessionManifest("s1", "Game.csproj", workspace.Root, [])
        {
            EventsLogPath = eventsLog
        };
        AlvorSenseJson.Save(AlvorSensePaths.Manifest(sessionDir), sessionManifest);
        AlvorSenseDiscoveryStore.Save(
            discoveryRoot,
            AlvorSenseDiscoveryStore.Create(sessionManifest, sessionDir, Environment.ProcessId, DateTimeOffset.UtcNow));

        string[] commands =
        [
            "render",
            "screenshot \"out/shots/01 frame.png\""
        ];
        var response = new AlvorSenseResponse(
            "req-1",
            Ok: true,
            CommandCount: 2,
            StateLine: "time=0.016 updates=1 renders=1 mouse=<0 0> cursor=Normal",
            OutputLines: ["time=0.016 updates=1 renders=1 mouse=<0 0> cursor=Normal"],
            ProcessExited: false,
            ExitCode: null,
            Error: null);

        AlvorSenseSendRecorder.Record(sessionDir, "s1", commands, response, discoveryRoot);

        var expectedShot = Path.GetFullPath("out/shots/01 frame.png", workspace.Root);
        Assert.IsTrue(AlvorSenseDiscoveryStore.TryLoad(discoveryRoot, "s1", out var manifest));
        Assert.AreEqual(expectedShot, manifest!.LatestScreenshotPath);

        var lines = File.ReadAllLines(eventsLog, Encoding.UTF8);
        Assert.AreEqual(1, lines.Length);
        using var doc = JsonDocument.Parse(lines[0]);
        Assert.AreEqual("batch", doc.RootElement.GetProperty("kind").GetString());
        Assert.AreEqual("2 command(s) ok", doc.RootElement.GetProperty("label").GetString());
        Assert.AreEqual(expectedShot, doc.RootElement.GetProperty("path").GetString());

        using var sendOut = new StringWriter();
        var sendCommand = new AlvorSenseSendCommand("s1", commands, TimeSpan.FromSeconds(5), 0);
        AlvorSenseForegroundResponses.WriteSend(response, sendCommand, sessionDir, sendOut);
        using var sendDoc = JsonDocument.Parse(sendOut.ToString());
        Assert.IsTrue(sendDoc.RootElement.GetProperty("ok").GetBoolean());
        Assert.AreEqual(2, sendDoc.RootElement.GetProperty("commandCount").GetInt32());

        var exitResponse = response with { ProcessExited = true, ExitCode = 0 };
        AlvorSenseSendRecorder.Record(sessionDir, "s1", ["quit"], exitResponse, discoveryRoot);
        Assert.IsFalse(File.Exists(AlvorSensePaths.DiscoveryManifest(discoveryRoot, "s1")));
    }

    /// <summary>Verifies path helpers produce expected live-events and discovery manifest paths.</summary>
    [TestMethod]
    public void Paths_LiveEventsAndDiscovery_ReturnExpectedPaths()
    {
        var sessionDir = AlvorSensePaths.SessionDir("demo");

        Assert.AreEqual(Path.Combine(sessionDir, "live-events.jsonl"), AlvorSensePaths.LiveEvents(sessionDir));
        StringAssert.EndsWith(AlvorSensePaths.DiscoveryRoot(), Path.Combine("AlvorKit", "AlvorSense"));
        StringAssert.EndsWith(
            AlvorSensePaths.DiscoveryManifest("demo"),
            Path.Combine("AlvorKit", "AlvorSense", "demo.json"));
    }
}
