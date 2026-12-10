namespace AlvorKit;

/// <summary>Verifies Bridge eval references, global-using generator output, heartbeat/frozen lane, and hot-patch ledger endpoints.</summary>
[TestClass]
public class BridgeEvalPatchTests
{
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    /// <summary>Verifies <c>AlvorKit.Bridge.Generator</c> publishes global usings and <c>GET /api/references</c> exports them.</summary>
    [TestMethod]
    public async Task ReferencesEndpointExportsAssembliesAndGeneratedGlobalUsings()
    {
        var dir = CreateTempDir();
        var root = new Injector().Scope<BridgeTestRootScope>();
        var graph = new InjectorScopeGraph(root, "RefApp");
        using var host = new BridgeHost(graph, new("RefApp", 0, dir));
        host.SetCompilationAssembly(typeof(BridgeEvalPatchTests).Assembly);
        host.AddGlobalUsing("Custom.Explicit.Namespace");
        var session = host.Start();

        try
        {
            using var client = new HttpClient();
            var raw = await client.GetStringAsync($"{session.Url}/api/references");
            var manifest = JsonSerializer.Deserialize<BridgeReferenceManifest>(raw, Json)!;

            Assert.IsTrue(manifest.AssemblyPaths.Any(p => p.EndsWith("AlvorKit.Bridge.dll", StringComparison.OrdinalIgnoreCase)));
            Assert.IsTrue(manifest.GlobalUsings.Contains("AlvorKit"));
            Assert.IsTrue(manifest.GlobalUsings.Contains("Custom.Explicit.Namespace"));
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    /// <summary>Verifies <c>GET /api/heartbeat</c> tracks frame beats and marks the lane frozen once the threshold elapses.</summary>
    [TestMethod]
    public async Task HeartbeatTracksBeatsAndTransitionsToFrozen()
    {
        var dir = CreateTempDir();
        var root = new Injector().Scope<BridgeTestRootScope>();
        var graph = new InjectorScopeGraph(root, "HbApp");
        using var host = new BridgeHost(graph, new("HbApp", 0, dir));
        host.SetHeartbeatThreshold(TimeSpan.FromMilliseconds(40));
        var session = host.Start();

        try
        {
            using var client = new HttpClient();
            var initial = JsonSerializer.Deserialize<BridgeHeartbeatSnapshot>(
                await client.GetStringAsync($"{session.Url}/api/heartbeat"), Json)!;
            Assert.IsTrue(initial.Enabled);
            Assert.IsFalse(initial.IsFrozen);
            Assert.AreEqual(0, initial.FrameCount);

            host.BeatHeartbeat();
            var fresh = JsonSerializer.Deserialize<BridgeHeartbeatSnapshot>(
                await client.GetStringAsync($"{session.Url}/api/heartbeat"), Json)!;
            Assert.AreEqual(1, fresh.FrameCount);
            Assert.IsFalse(fresh.IsFrozen);

            await Task.Delay(80);
            var stalled = JsonSerializer.Deserialize<BridgeHeartbeatSnapshot>(
                await client.GetStringAsync($"{session.Url}/api/heartbeat"), Json)!;
            Assert.IsTrue(stalled.IsFrozen);
            Assert.IsTrue(stalled.HeartbeatAgeMs >= 40);
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    /// <summary>Verifies <c>GET /api/patch</c> reports disabled cleanly and <c>POST /api/patch</c> returns 409 without a manifest.</summary>
    [TestMethod]
    public async Task PatchEndpointsReportDisabledByDefault()
    {
        var dir = CreateTempDir();
        var root = new Injector().Scope<BridgeTestRootScope>();
        var graph = new InjectorScopeGraph(root, "NoPatchApp");
        using var host = new BridgeHost(graph, new("NoPatchApp", 0, dir));
        var session = host.Start();

        try
        {
            using var client = new HttpClient();
            var caps = JsonSerializer.Deserialize<BridgePatchCapabilities>(
                await client.GetStringAsync($"{session.Url}/api/patch"), Json)!;
            Assert.IsFalse(caps.Enabled);
            Assert.IsNull(caps.Launch);
            Assert.AreEqual(0, caps.Modules.Length);

            using var req = new HttpRequestMessage(HttpMethod.Post, $"{session.Url}/api/patch");
            req.Headers.Add("X-Bridge-Token", session.Token);
            req.Content = new StringContent("{}", Encoding.UTF8, "application/json");
            using var res = await client.SendAsync(req);
            Assert.AreEqual(HttpStatusCode.Conflict, res.StatusCode);
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    /// <summary>Verifies full hot-patch validation, generation advancement, idempotency, history, and failure handling via HTTP.</summary>
    [TestMethod]
    public async Task PatchLedgerAppliesValidatesReplaysAndMarksRestartRequired()
    {
        var dir = CreateTempDir();
        var assembly = typeof(BridgeEvalPatchTests).Assembly;
        var launch = CreateLaunchManifest(assembly);
        var runtime = new FakePatchRuntime();
        var notifiedTypes = new List<Type>();
        var handlerWarnings = Array.Empty<string>();
        var ledger = new BridgePatchLedger(
            assembly,
            launch,
            BridgePatchLedger.DefaultMaximumDeltaBytes,
            runtime,
            types =>
            {
                notifiedTypes.AddRange(types);
                return handlerWarnings;
            });

        var root = new Injector().Scope<BridgeTestRootScope>();
        var graph = new InjectorScopeGraph(root, "PatchApp");
        using var host = new BridgeHost(graph, new("PatchApp", 0, dir));
        host.SetPatchLedgerForTest(ledger);
        var session = host.Start();

        try
        {
            using var client = new HttpClient();
            var caps = JsonSerializer.Deserialize<BridgePatchCapabilities>(
                await client.GetStringAsync($"{session.Url}/api/patch"), Json)!;
            Assert.IsTrue(caps.Enabled);
            Assert.AreEqual(launch.ModuleMvid, caps.Modules[0].ModuleMvid);
            Assert.AreEqual(0, caps.Modules[0].Generation);

            var method = typeof(PatchTargetSample).GetMethod(nameof(PatchTargetSample.Compute))!;
            var apply1 = CreatePatchRequest("upd-1", launch, 0, "src-0", "src-1", method);
            var res1 = await PostPatchAsync(client, session, apply1);
            Assert.AreEqual("Applied", res1.Status);
            Assert.AreEqual(1, res1.Generation);
            Assert.AreEqual(1, runtime.ApplyCount);
            Assert.IsTrue(notifiedTypes.Contains(typeof(PatchTargetSample)));

            // Idempotent replay of the same UpdateId returns the cached result without re-applying.
            var replay = await PostPatchAsync(client, session, apply1);
            Assert.AreEqual("Applied", replay.Status);
            Assert.AreEqual(1, replay.Generation);
            Assert.AreEqual(1, runtime.ApplyCount);

            // Stale expected generation is rejected without advancing state.
            var stale = CreatePatchRequest("upd-stale", launch, 0, "src-0", "src-2", method);
            var staleRes = await PostPatchAsync(client, session, stale);
            Assert.AreEqual("Rejected", staleRes.Status);
            Assert.AreEqual(1, staleRes.Generation);

            // Non-MethodDef token is rejected.
            var badToken = apply1 with { UpdateId = "upd-bad", ExpectedGeneration = 1, PreviousSourceHash = "src-1", ExpectedMethodToken = 0x02000001 };
            var badRes = await PostPatchAsync(client, session, badToken);
            Assert.AreEqual("Rejected", badRes.Status);

            // Handler warning marks RestartRequired and blocks further patches.
            handlerWarnings = ["cache reset failed"];
            var warnReq = CreatePatchRequest("upd-2", launch, 1, "src-1", "src-2", method);
            var warnRes = await PostPatchAsync(client, session, warnReq);
            Assert.AreEqual("AppliedWithHandlerWarnings", warnRes.Status);
            Assert.IsTrue(warnRes.RestartRequired);
            Assert.AreEqual(2, warnRes.Generation);

            var afterWarn = CreatePatchRequest("upd-3", launch, 2, "src-2", "src-3", method);
            var blockedRes = await PostPatchAsync(client, session, afterWarn);
            Assert.AreEqual("Rejected", blockedRes.Status);
            Assert.IsTrue(blockedRes.RestartRequired);

            var finalCaps = JsonSerializer.Deserialize<BridgePatchCapabilities>(
                await client.GetStringAsync($"{session.Url}/api/patch"), Json)!;
            Assert.IsTrue(finalCaps.RestartRequired);
            Assert.AreEqual(2, finalCaps.Modules[0].Generation);
            Assert.IsTrue(finalCaps.History.Length >= 4);

            var timeline = await client.GetStringAsync($"{session.Url}/api/timeline");
            Assert.IsTrue(timeline.Contains("\"category\":\"Patch\"", StringComparison.Ordinal));
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    /// <summary>Verifies eval route rejects malformed bodies and reports invalid/ended scopes cleanly.</summary>
    [TestMethod]
    public async Task EvalEndpointValidatesPayloadsAndEndedScopes()
    {
        var dir = CreateTempDir();
        var root = new Injector().Scope<BridgeTestRootScope>();
        var graph = new InjectorScopeGraph(root, "EvalApp");
        using var host = new BridgeHost(graph, new("EvalApp", 0, dir));
        var session = host.Start();

        try
        {
            using var client = new HttpClient();
            using var badReq = new HttpRequestMessage(HttpMethod.Post, $"{session.Url}/api/scopes/1/eval");
            badReq.Headers.Add("X-Bridge-Token", session.Token);
            badReq.Content = new StringContent("{\"entryType\":\"\"}", Encoding.UTF8, "application/json");
            using var badRes = await client.SendAsync(badReq);
            Assert.AreEqual(HttpStatusCode.BadRequest, badRes.StatusCode);

            var missingScopeReq = new BridgeEvalRequest("SomeCmd", [1, 2, 3], null, false);
            using var missingReq = new HttpRequestMessage(HttpMethod.Post, $"{session.Url}/api/scopes/999/eval");
            missingReq.Headers.Add("X-Bridge-Token", session.Token);
            missingReq.Content = new StringContent(JsonSerializer.Serialize(missingScopeReq, Json), Encoding.UTF8, "application/json");
            using var missingRes = await client.SendAsync(missingReq);
            Assert.AreEqual(HttpStatusCode.OK, missingRes.StatusCode);
            var evalResult = JsonSerializer.Deserialize<BridgeEvalResult>(await missingRes.Content.ReadAsStringAsync(), Json)!;
            Assert.AreEqual("ScopeEnded", evalResult.Status);
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    private static async Task<BridgePatchApplyResult> PostPatchAsync(
        HttpClient client,
        BridgeSessionManifest session,
        BridgePatchApplyRequest request)
    {
        using var message = new HttpRequestMessage(HttpMethod.Post, $"{session.Url}/api/patch");
        message.Headers.Add("X-Bridge-Token", session.Token);
        message.Content = new StringContent(JsonSerializer.Serialize(request, Json), Encoding.UTF8, "application/json");
        using var response = await client.SendAsync(message);
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        return JsonSerializer.Deserialize<BridgePatchApplyResult>(await response.Content.ReadAsStringAsync(), Json)!;
    }

    private static BridgePatchLaunchManifest CreateLaunchManifest(Assembly assembly)
    {
        var assemblyPath = Path.GetFullPath(assembly.Location);
        var pdbPath = Path.ChangeExtension(assemblyPath, ".pdb");
        return new(
            1,
            assemblyPath + ".csproj",
            assemblyPath,
            pdbPath,
            BridgePatchEnvironment.HashFile(assemblyPath),
            BridgePatchEnvironment.HashFile(pdbPath),
            assembly.ManifestModule.ModuleVersionId.ToString("N"),
            "proj-hash-1",
            "11.0.0",
            pdbPath);
    }

    private static BridgePatchApplyRequest CreatePatchRequest(
        string updateId,
        BridgePatchLaunchManifest launch,
        int expectedGeneration,
        string prevHash,
        string nextHash,
        MethodInfo method)
    {
        byte[] meta = [1, 2, 3];
        byte[] il = [4, 5, 6];
        byte[] pdb = [7, 8, 9];
        return new(
            updateId,
            launch.ModuleMvid,
            expectedGeneration,
            prevHash,
            nextHash,
            launch.ProjectIdentityHash,
            method.MetadataToken,
            [method.DeclaringType!.MetadataToken],
            meta,
            Hash(meta),
            il,
            Hash(il),
            pdb,
            Hash(pdb),
            "BridgeEvalPatchTests.cs",
            "PatchTargetSample.Compute");
    }

    private static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

    private static string CreateTempDir()
    {
        var path = Path.Join(Path.GetTempPath(), "alvor-bridge-ep-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }

    private class FakePatchRuntime : IBridgePatchRuntime
    {
        private int applyCount;

        public int ApplyCount => applyCount;

        public bool IsSupported => true;

        public void ApplyUpdate(Assembly assembly, ReadOnlySpan<byte> metadataDelta, ReadOnlySpan<byte> ilDelta, ReadOnlySpan<byte> pdbDelta) =>
            applyCount++;
    }

    private class PatchTargetSample
    {
        public int Compute(int x) => x + 1;
    }
}
