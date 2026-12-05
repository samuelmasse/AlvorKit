namespace AlvorKit;

/// <summary>Owns a loopback HTTP and SSE AlvorBridge host exposing a running process's live scope hierarchy.</summary>
/// <param name="graph">Authoritative tracked injector scope graph observed by this host.</param>
/// <param name="options">Loopback binding and discovery manifest configuration.</param>
public class BridgeHost(InjectorScopeGraph graph, BridgeHostOptions options) : IDisposable
{
    /// <summary>Current AlvorBridge HTTP and discovery schema version.</summary>
    public const int ProtocolVersion = 1;

    private const int SsePollIntervalMs = 100;
    private const int SsePingIntervalMs = 15_000;
    private const string UiCspHeader = "Content-Security-Policy: default-src 'self' 'unsafe-inline'; connect-src 'self'\r\n";

    private readonly CancellationTokenSource stopping = new();
    private TcpListener? listener;
    private Task? acceptLoop;
    private BridgeSessionManifest? session;
    private int disposed;

    /// <summary>Gets the active session manifest after <see cref="Start"/> completes.</summary>
    public BridgeSessionManifest Session =>
        session ?? throw new InvalidOperationException("AlvorBridge host has not started.");

    /// <summary>Starts listening on loopback, writes the per-user discovery manifest, and returns the session.</summary>
    public BridgeSessionManifest Start()
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);

        if (listener != null)
            throw new InvalidOperationException("AlvorBridge host is already running.");

        BridgeListener.Validate(options);
        Directory.CreateDirectory(options.DiscoveryDirectory);

        listener = BridgeListener.Bind(options.Port, options.PortCount);

        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var sessionId = Guid.NewGuid().ToString("N");
        var manifestPath = Path.Join(options.DiscoveryDirectory, sessionId + ".json");
        var url = $"http://127.0.0.1:{port}";
        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));

        session = new(
            ProtocolVersion,
            sessionId,
            options.Name,
            Environment.ProcessId,
            port,
            url,
            token,
            DateTimeOffset.UtcNow,
            manifestPath);

        BridgeListener.WriteManifest(session);
        acceptLoop = Task.Run(AcceptLoopAsync);
        return session;
    }

    /// <summary>Stops listening, closes active SSE streams, and removes the discovery manifest.</summary>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0)
            return;

        stopping.Cancel();
        listener?.Stop();

        try
        {
            acceptLoop?.GetAwaiter().GetResult();
        }
        catch (Exception exception) when (
            exception is OperationCanceledException
            or ObjectDisposedException
            or SocketException)
        {
        }

        if (session != null && File.Exists(session.ManifestPath))
            File.Delete(session.ManifestPath);

        stopping.Dispose();
    }

    private async Task AcceptLoopAsync()
    {
        while (!stopping.IsCancellationRequested)
        {
            TcpClient client;

            try
            {
                client = await listener!.AcceptTcpClientAsync(stopping.Token);
            }
            catch (Exception exception) when (
                exception is OperationCanceledException
                or ObjectDisposedException
                or SocketException && stopping.IsCancellationRequested)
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

                var active = session!;

                if (!BridgeHttp.IsAllowedLoopbackRequest(request, active.Port))
                {
                    await BridgeHttp.WriteJsonAsync(
                        stream,
                        403,
                        "Forbidden",
                        new { error = "Forbidden loopback host or cross-site origin." },
                        stopping.Token);
                    return;
                }

                if (!request.Method.Equals("GET", StringComparison.Ordinal))
                {
                    await BridgeHttp.WriteJsonAsync(
                        stream,
                        405,
                        "Method Not Allowed",
                        new { error = "Only GET requests are supported." },
                        stopping.Token);
                    return;
                }

                await RouteGetAsync(stream, request, active);
            }
            catch (Exception exception) when (
                exception is IOException
                or SocketException
                or OperationCanceledException
                or ObjectDisposedException)
            {
            }
        }
    }

    private Task RouteGetAsync(Stream stream, BridgeHttpRequest request, BridgeSessionManifest active) => request.Path switch
    {
        "/" or "/index.html" => BridgeHttp.WriteResponseAsync(
            stream,
            200,
            "OK",
            "text/html; charset=utf-8",
            BridgeUiPage.Html,
            UiCspHeader,
            stopping.Token),
        "/api/session" => BridgeHttp.WriteJsonAsync(
            stream,
            200,
            "OK",
            BridgeSessionSummary.From(active),
            stopping.Token),
        "/api/scopes" => BridgeHttp.WriteJsonAsync(
            stream,
            200,
            "OK",
            BridgeScopeGraph.From(graph.Snapshot(request.HasQueryFlag("ended"))),
            stopping.Token),
        "/api/events" => StreamScopesAsync(stream, request.HasQueryFlag("ended")),
        _ => BridgeHttp.WriteJsonAsync(
            stream,
            404,
            "Not Found",
            new { error = $"Unknown route '{request.Path}'." },
            stopping.Token),
    };

    private async Task StreamScopesAsync(Stream stream, bool includeEnded)
    {
        await BridgeHttp.WriteSseHeadersAsync(stream, stopping.Token);

        var initial = graph.Snapshot(includeEnded);
        var lastRevision = initial.Revision;
        await BridgeHttp.WriteSseEventAsync(stream, "scopes", BridgeScopeGraph.From(initial), stopping.Token);

        var elapsedSincePing = 0;

        while (!stopping.IsCancellationRequested)
        {
            await Task.Delay(SsePollIntervalMs, stopping.Token);
            elapsedSincePing += SsePollIntervalMs;

            var currentRevision = graph.Revision;

            if (currentRevision != lastRevision)
            {
                var snapshot = graph.Snapshot(includeEnded);
                lastRevision = snapshot.Revision;
                await BridgeHttp.WriteSseEventAsync(stream, "scopes", BridgeScopeGraph.From(snapshot), stopping.Token);
                elapsedSincePing = 0;
                continue;
            }

            if (elapsedSincePing >= SsePingIntervalMs)
            {
                await BridgeHttp.WriteSsePingAsync(stream, stopping.Token);
                elapsedSincePing = 0;
            }
        }
    }
}
