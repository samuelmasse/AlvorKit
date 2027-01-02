namespace AlvorKit;

/// <summary>Resident loopback HTTP/1.1 + SSE daemon exposing mount, reload, verify, gallery, history, and window control.</summary>
/// <param name="backend">Workbench host backend handling mounted story and verification operations.</param>
/// <param name="options">Loopback port, manifest directory, retention limits, and idle auto-shutdown options.</param>
public class WorkbenchServer(IWorkbenchBackend backend, WorkbenchServerOptions options) : IDisposable
{
    private readonly CancellationTokenSource stopping = new();
    private readonly WorkbenchEventHub events = new();
    private readonly WorkbenchFrameHistory history = new(options.HistoryCapacity, options.VerifyCacheCapacity);
    private readonly long startedTicks = Stopwatch.GetTimestamp();
    private RuntimeState runtime;

    /// <summary>Gets the active discovery manifest after <see cref="Start"/> completes.</summary>
    public WorkbenchManifest Manifest =>
        runtime.Manifest ?? throw new InvalidOperationException("WorkbenchServer has not started.");

    /// <summary>Gets the full file path of the discovery manifest on disk.</summary>
    public string ManifestPath =>
        runtime.ManifestPath ?? throw new InvalidOperationException("WorkbenchServer has not started.");

    /// <summary>Gets the live SSE hub for <c>frame</c>, <c>reload</c>, <c>verify</c>, <c>audit</c>, and <c>interaction</c>.</summary>
    public WorkbenchEventHub Events => events;

    /// <summary>Gets the in-memory frame and verify contact-sheet history ring buffer.</summary>
    public WorkbenchFrameHistory History => history;

    /// <summary>Binds the loopback listener, writes the discovery manifest, and starts request and idle loops.</summary>
    public WorkbenchManifest Start()
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref runtime.Disposed) != 0, this);

        if (runtime.Listener != null)
            throw new InvalidOperationException("WorkbenchServer is already running.");

        ValidateOptions(options);
        Directory.CreateDirectory(options.ManifestDirectory);

        runtime.Listener = BindListener(options.Port, options.PortCount);
        var port = ((IPEndPoint)runtime.Listener.LocalEndpoint).Port;
        var sessionId = Guid.NewGuid().ToString("N");
        var url = $"http://127.0.0.1:{port}";
        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        var manifest = new WorkbenchManifest(
            sessionId,
            options.Name,
            Path.GetFullPath(options.RepoRoot),
            Path.GetFullPath(options.ProjectPath),
            Environment.ProcessId,
            port,
            url,
            token,
            options.BaseFingerprint,
            DateTimeOffset.UtcNow);

        runtime.Manifest = manifest;
        runtime.ManifestPath = WorkbenchManifestStore.ManifestPathFor(options.ManifestDirectory, options.ProjectPath);
        runtime.Router = new(backend, events, history, manifest, startedTicks);
        Volatile.Write(ref runtime.LastActivityTicks, Stopwatch.GetTimestamp());

        WorkbenchManifestStore.Write(runtime.ManifestPath, manifest);
        runtime.AcceptLoop = Task.Run(AcceptLoopAsync);

        if (options.IdleTimeout > TimeSpan.Zero)
            runtime.IdleLoop = Task.Run(IdleWatchLoopAsync);

        return manifest;
    }

    /// <summary>Resets the idle auto-shutdown timer (for example after <c>--watch</c> UI interaction or file save).</summary>
    public void NotifyActivity() => Volatile.Write(ref runtime.LastActivityTicks, Stopwatch.GetTimestamp());

    /// <summary>Records one rendered PNG frame into history and publishes <c>frame</c> and optional <c>audit</c> SSE events.</summary>
    public WorkbenchHistoryItem PublishFrame(
        string story,
        string viewport,
        float scale,
        int width,
        int height,
        BridgeUiAuditReport? audit,
        byte[] pngBytes)
    {
        var errors = audit?.ErrorCount ?? 0;
        var warnings = audit?.WarningCount ?? 0;
        var entry = history.AddFrame(story, viewport, scale, width, height, errors, warnings, pngBytes);
        events.Publish("frame", new WorkbenchFrameEvent(
            entry.FrameId, entry.Story, entry.Viewport, entry.Scale,
            entry.Width, entry.Height, entry.ErrorCount, entry.WarningCount, entry.TimestampUtc));

        if (audit != null)
            events.Publish("audit", audit);

        return entry;
    }

    /// <summary>Stops listening, closes active SSE streams, cancels background tasks, and removes the manifest file.</summary>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref runtime.Disposed, 1) != 0)
            return;

        stopping.Cancel();
        runtime.Listener?.Stop();

        WaitQuietly(runtime.AcceptLoop);
        WaitQuietly(runtime.IdleLoop);

        if (runtime.ManifestPath != null)
            WorkbenchManifestStore.Delete(runtime.ManifestPath);

        stopping.Dispose();
    }

    private async Task AcceptLoopAsync()
    {
        while (!stopping.IsCancellationRequested)
        {
            TcpClient client;

            try
            {
                client = await runtime.Listener!.AcceptTcpClientAsync(stopping.Token);
            }
            catch (Exception ex) when (
                ex is OperationCanceledException or ObjectDisposedException or SocketException
                && stopping.IsCancellationRequested)
            {
                break;
            }

            RunClient(client);
        }
    }

    private void RunClient(TcpClient client) => Task.Run(() => HandleClientAsync(client));

    private async Task HandleClientAsync(TcpClient client)
    {
        using (client)
        {
            await using var stream = client.GetStream();

            try
            {
                var request = await WorkbenchHttp.ReadRequestAsync(stream, stopping.Token);

                if (request == null)
                    return;

                NotifyActivity();
                var active = runtime.Manifest!;

                if (!WorkbenchHttp.IsAllowedLoopbackRequest(request, active.Port))
                {
                    await WorkbenchHttp.WriteJsonAsync(
                        stream, 403, "Forbidden", new { error = "Forbidden loopback host or cross-site origin." }, stopping.Token);
                    return;
                }

                if (request.Method.Equals("GET", StringComparison.Ordinal))
                {
                    await runtime.Router!.RouteGetAsync(stream, request, stopping.Token);
                    return;
                }

                if (request.Method.Equals("POST", StringComparison.Ordinal))
                {
                    if (!WorkbenchHttp.HasValidToken(request, active.Token))
                    {
                        await WorkbenchHttp.WriteJsonAsync(
                            stream, 401, "Unauthorized", new { error = "Missing or invalid X-Workbench-Token." }, stopping.Token);
                        return;
                    }

                    await runtime.Router!.RoutePostAsync(stream, request, stopping.Token);
                    return;
                }

                await WorkbenchHttp.WriteJsonAsync(
                    stream, 405, "Method Not Allowed", new { error = $"Method '{request.Method}' is not supported." }, stopping.Token);
            }
            catch (Exception ex) when (ex is IOException or SocketException or OperationCanceledException or ObjectDisposedException)
            {
            }
            catch (Exception ex)
            {
                try
                {
                    await WorkbenchHttp.WriteJsonAsync(
                        stream, 500, "Internal Server Error", new { error = ex.Message }, stopping.Token);
                }
                catch
                {
                }
            }
        }
    }

    private async Task IdleWatchLoopAsync()
    {
        var interval = TimeSpan.FromSeconds(Math.Clamp(options.IdleTimeout.TotalSeconds / 4.0, 0.25, 5.0));

        while (!stopping.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(interval, stopping.Token);
            }
            catch (OperationCanceledException)
            {
                break;
            }

            if (backend.IsWindowVisible)
            {
                NotifyActivity();
                continue;
            }

            var last = Volatile.Read(ref runtime.LastActivityTicks);

            if (Stopwatch.GetElapsedTime(last) >= options.IdleTimeout)
            {
                backend.RequestShutdown();
                break;
            }
        }
    }

    private static TcpListener BindListener(int startPort, int portCount)
    {
        if (startPort == 0 || portCount == 1)
        {
            var single = new TcpListener(IPAddress.Loopback, startPort);
            single.Start();
            return single;
        }

        for (var offset = 0; offset < portCount; offset++)
        {
            var candidate = new TcpListener(IPAddress.Loopback, startPort + offset);

            try
            {
                candidate.Start();
                return candidate;
            }
            catch (SocketException ex) when (ex.SocketErrorCode == SocketError.AddressAlreadyInUse)
            {
                candidate.Stop();
            }
        }

        throw new IOException($"All workbench loopback ports {startPort}..{startPort + portCount - 1} are in use.");
    }

    private static void ValidateOptions(WorkbenchServerOptions opts)
    {
        if (string.IsNullOrWhiteSpace(opts.Name))
            throw new ArgumentException("Workbench server name must not be empty.", nameof(opts));

        if (opts.Port < 0 || opts.Port > IPEndPoint.MaxPort)
            throw new ArgumentOutOfRangeException(nameof(opts), "Workbench port must be between 0 and 65535.");

        if (opts.PortCount <= 0)
            throw new ArgumentOutOfRangeException(nameof(opts), "Workbench port count must be positive.");

        if (opts.Port == 0 && opts.PortCount != 1)
            throw new ArgumentOutOfRangeException(nameof(opts), "Ephemeral port 0 requires PortCount == 1.");

        if (string.IsNullOrWhiteSpace(opts.ManifestDirectory))
            throw new ArgumentException("Manifest directory must not be empty.", nameof(opts));
    }

    private static void WaitQuietly(Task? task)
    {
        if (task == null)
            return;

        try
        {
            task.GetAwaiter().GetResult();
        }
        catch (Exception ex) when (ex is OperationCanceledException or ObjectDisposedException or SocketException)
        {
        }
    }

    private struct RuntimeState
    {
        public TcpListener? Listener;
        public Task? AcceptLoop;
        public Task? IdleLoop;
        public WorkbenchManifest? Manifest;
        public string? ManifestPath;
        public WorkbenchServerRouter? Router;
        public long LastActivityTicks;
        public int Disposed;
    }
}
