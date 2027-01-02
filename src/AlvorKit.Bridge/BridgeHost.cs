namespace AlvorKit;

/// <summary>Owns a loopback HTTP and SSE AlvorBridge host exposing a running process's live scope hierarchy and ECS state.</summary>
/// <param name="graph">Authoritative tracked injector scope graph observed by this host.</param>
/// <param name="options">Loopback binding and discovery manifest configuration.</param>
public partial class BridgeHost(InjectorScopeGraph graph, BridgeHostOptions options) : IDisposable
{
    /// <summary>Current AlvorBridge HTTP and discovery schema version.</summary>
    public const int ProtocolVersion = 1;
    private const string AlvorSenseSessionEnvVar = "ALVORSENSE_SESSION_ID";

    private readonly CancellationTokenSource stopping = new();
    private readonly BridgeTelemetry telemetry = new();
    private readonly BridgeExtensions extensions = new();
    private BridgeFramePump? framePump;
    private BridgeRouteDispatcher? dispatcher;
    private RuntimeState runtime;

    /// <summary>Gets the active session manifest after <see cref="Start"/> completes.</summary>
    public BridgeSessionManifest Session =>
        runtime.Session ?? throw new InvalidOperationException("AlvorBridge host has not started.");

    /// <summary>Creates an AlvorBridge host that marshals live ECS reads and writes onto <paramref name="framePump"/>.</summary>
    public BridgeHost(InjectorScopeGraph graph, BridgeHostOptions options, BridgeFramePump framePump)
        : this(graph, options)
    {
        ArgumentNullException.ThrowIfNull(framePump);
        this.framePump = framePump;
    }

    /// <summary>Starts listening on loopback, writes the per-user discovery manifest, and returns the session.</summary>
    public BridgeSessionManifest Start()
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref runtime.Disposed) != 0, this);

        if (runtime.Listener != null)
            throw new InvalidOperationException("AlvorBridge host is already running.");

        BridgeListener.Validate(options);
        Directory.CreateDirectory(options.DiscoveryDirectory);

        runtime.Listener = BridgeListener.Bind(options.Port, options.PortCount);

        var port = ((IPEndPoint)runtime.Listener.LocalEndpoint).Port;
        var sessionId = Guid.NewGuid().ToString("N");
        var manifestPath = Path.Join(options.DiscoveryDirectory, sessionId + ".json");
        var url = $"http://127.0.0.1:{port}";
        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        var senseSessionId = runtime.AlvorSenseSessionId ?? ReadAlvorSenseSessionId();

        runtime.Session = new(
            ProtocolVersion, sessionId, options.Name, Environment.ProcessId,
            port, url, token, DateTimeOffset.UtcNow, manifestPath, senseSessionId);

        dispatcher = new(graph, telemetry, extensions, framePump);
        BridgeListener.WriteManifest(runtime.Session);
        telemetry.ScopeLog.SeedActive(graph.Snapshot());
        telemetry.Code.Heartbeat.Start();
        graph.Changed += RecordScopeChange;
        graph.InstanceOwned += RecordServiceInstance;
        runtime.AcceptLoop = Task.Run(AcceptLoopAsync);
        return runtime.Session;
    }

    /// <summary>Stops listening, closes active SSE streams, cancels frame work, and removes the discovery manifest.</summary>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref runtime.Disposed, 1) != 0)
            return;

        graph.Changed -= RecordScopeChange;
        graph.InstanceOwned -= RecordServiceInstance;
        framePump?.Cancel();
        telemetry.Code.Dispose();
        stopping.Cancel();
        runtime.Listener?.Stop();

        try { runtime.AcceptLoop?.GetAwaiter().GetResult(); }
        catch (Exception ex) when (ex is OperationCanceledException or ObjectDisposedException or SocketException) { }

        if (runtime.Session != null && File.Exists(runtime.Session.ManifestPath))
            File.Delete(runtime.Session.ManifestPath);

        stopping.Dispose();
    }

    private async Task AcceptLoopAsync()
    {
        while (!stopping.IsCancellationRequested)
        {
            TcpClient client;

            try { client = await runtime.Listener!.AcceptTcpClientAsync(stopping.Token); }
            catch (Exception exception) when (
                exception is OperationCanceledException or ObjectDisposedException or SocketException
                && stopping.IsCancellationRequested)
            {
                break;
            }

            DispatchClient(client);
        }
    }

    private void DispatchClient(TcpClient client) => Task.Run(() => HandleClientAsync(client));

    private async Task HandleClientAsync(TcpClient client)
    {
        using (client)
        {
            await using var stream = client.GetStream();

            try
            {
                var request = await BridgeHttp.ReadRequestAsync(stream, stopping.Token);

                if (request == null)
                    return;

                var active = runtime.Session!;

                if (!BridgeHttp.IsAllowedLoopbackRequest(request, active.Port))
                {
                    await BridgeHttp.WriteJsonAsync(
                        stream, 403, "Forbidden", new { error = "Forbidden loopback host or cross-site origin." }, stopping.Token);
                    return;
                }

                if (request.Method.Equals("GET", StringComparison.Ordinal))
                {
                    await dispatcher!.RouteGetAsync(stream, request, active, stopping.Token);
                    return;
                }

                if (IsMutationMethod(request.Method))
                {
                    if (!BridgeHttp.HasValidToken(request, active.Token))
                    {
                        await BridgeHttp.WriteJsonAsync(
                            stream, 401, "Unauthorized", new { error = "Missing or invalid X-Bridge-Token." }, stopping.Token);
                        return;
                    }

                    await BridgeMutationDispatcher.RouteAsync(
                        stream, request, graph, telemetry, extensions, framePump, stopping.Token);
                    return;
                }

                await BridgeHttp.WriteJsonAsync(
                    stream, 405, "Method Not Allowed", new { error = $"Method '{request.Method}' is not supported." }, stopping.Token);
            }
            catch (Exception exception) when (
                exception is IOException or SocketException or OperationCanceledException or ObjectDisposedException)
            {
            }
            catch (Exception exception)
            {
                try
                {
                    await BridgeHttp.WriteJsonAsync(
                        stream, 500, "Internal Server Error", new { error = exception.Message }, stopping.Token);
                }
                catch { }
            }
        }
    }

    private static bool IsMutationMethod(string method) =>
        method.Equals("POST", StringComparison.Ordinal)
        || method.Equals("PATCH", StringComparison.Ordinal)
        || method.Equals("DELETE", StringComparison.Ordinal);

    private static string? ReadAlvorSenseSessionId()
    {
        var raw = Environment.GetEnvironmentVariable(AlvorSenseSessionEnvVar);
        return string.IsNullOrWhiteSpace(raw) ? null : raw.Trim();
    }

    private void RecordScopeChange(InjectorScopeChange change)
    {
        if (change.Kind == InjectorScopeChangeKind.Ended)
            telemetry.EntTable.RemoveScope(change.Node.Id.Value);

        telemetry.ScopeLog.Record(change);
    }

    private void RecordServiceInstance(InjectorScopeInstanceAdded added) =>
        telemetry.ScopeLog.RecordService(added, graph.Revision);

    private struct RuntimeState
    {
        public TcpListener? Listener;
        public Task? AcceptLoop;
        public BridgeSessionManifest? Session;
        public string? AlvorSenseSessionId;
        public int Disposed;
    }
}
