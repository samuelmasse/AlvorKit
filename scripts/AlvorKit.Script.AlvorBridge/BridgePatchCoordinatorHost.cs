namespace AlvorKit;

/// <summary>Detached background process that holds the Roslyn EnC generation chain for one Bridge session.</summary>
/// <param name="sessionId">Target AlvorBridge session identifier.</param>
/// <param name="discoveryDir">Optional custom Bridge discovery directory.</param>
[ExcludeFromCodeCoverage(Justification = "Long-lived local process host exercised via CLI integration.")]
internal class BridgePatchCoordinatorHost(string sessionId, string? discoveryDir)
{
    private readonly CancellationTokenSource lifetime = new();
    private readonly SemaphoreSlim applyGate = new(1, 1);
    private readonly Lock statusGate = new();
    private BridgePatchCoordinatorResponse status = new(true, "starting", 0, null, null, null);
    private BridgePatchCoordinatorManifest? manifest;
    private BridgePatchBaseline? baseline;
    private BridgeHttpClient? client;

    /// <summary>Initializes the Roslyn MSBuild baseline from <c>GET /api/patch</c> and serves pipe requests until stopped.</summary>
    internal async Task<int> RunAsync()
    {
        var manifestPath = BridgePatchCoordinatorPaths.Manifest(discoveryDir, sessionId);

        try
        {
            var session = BridgeHttpClient.ResolveSession(sessionId, discoveryDir);
            client = new(session);
            var caps = await client.GetAsync<BridgePatchCapabilities>("/api/patch", lifetime.Token);

            if (!caps.Enabled || caps.Launch == null)
                throw new InvalidOperationException(caps.DisabledReason ?? "Hot Patch is disabled on the target session.");

            baseline = await BridgePatchBaseline.CreateAsync(caps.Launch, lifetime.Token);
            var initialManifest = BridgePatchCoordinatorPaths.ReadJsonFile<BridgePatchCoordinatorManifest>(manifestPath);
            manifest = initialManifest with
            {
                ProcessId = Environment.ProcessId,
                Ready = true,
                Generation = baseline.Generation,
                State = "ready",
                ProjectPath = caps.Launch.ProjectPath,
                Error = null
            };
            SetStatus(new(true, "ready", baseline.Generation, null, null, null));

            var handlers = new List<Task>();

            while (!lifetime.IsCancellationRequested)
            {
                var pipe = new NamedPipeServerStream(
                    manifest.PipeName,
                    PipeDirection.InOut,
                    NamedPipeServerStream.MaxAllowedServerInstances,
                    PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);

                try
                {
                    await pipe.WaitForConnectionAsync(lifetime.Token);
                    handlers.Add(HandleAsync(pipe));
                    handlers.RemoveAll(static t => t.IsCompleted);
                }
                catch
                {
                    await pipe.DisposeAsync();
                    throw;
                }
            }

            await Task.WhenAll(handlers);
            return 0;
        }
        catch (OperationCanceledException) when (lifetime.IsCancellationRequested)
        {
            return 0;
        }
        catch (Exception exception)
        {
            FailStartup(manifestPath, exception.Message);
            return 1;
        }
        finally
        {
            if (manifest != null && CurrentStatus().State == "stopping")
                SetStatus(new(true, "stopped", baseline?.Generation ?? 0, null, null, null));

            baseline?.Dispose();
            client?.Dispose();
            applyGate.Dispose();
            lifetime.Dispose();
        }
    }

    private async Task HandleAsync(NamedPipeServerStream pipe)
    {
        await using (pipe)
        {
            BridgePatchCoordinatorResponse response;

            try
            {
                var request = await BridgePatchCoordinatorPaths.ReadPipeAsync<BridgePatchCoordinatorRequest>(pipe, lifetime.Token);
                response = request.Operation switch
                {
                    "apply" => await ApplyAsync(request),
                    "status" => CurrentStatus(),
                    "stop" => Stop(),
                    _ => new(false, "rejected", CurrentStatus().Generation, null, null, "Unknown coordinator operation.")
                };
            }
            catch (Exception exception)
            {
                response = new(false, "failed", CurrentStatus().Generation, null, null, exception.Message);
            }

            await BridgePatchCoordinatorPaths.WritePipeAsync(pipe, response, CancellationToken.None);
        }
    }

    private async Task<BridgePatchCoordinatorResponse> ApplyAsync(BridgePatchCoordinatorRequest request)
    {
        if (!await applyGate.WaitAsync(0, lifetime.Token))
            return new(false, "busy", CurrentStatus().Generation, null, null, "Another hot patch is already in progress.");

        try
        {
            var sourcePath = Path.GetFullPath(request.SourcePath ?? throw new InvalidDataException("Source path is required."));

            if (!File.Exists(sourcePath))
                throw new FileNotFoundException("Source file was not found.", sourcePath);

            var updateId = string.IsNullOrWhiteSpace(request.UpdateId)
                ? "patch-" + DateTimeOffset.UtcNow.ToString("yyyyMMddHHmmssfff", CultureInfo.InvariantCulture)
                : request.UpdateId;

            var sourceText = await File.ReadAllTextAsync(sourcePath, lifetime.Token);
            var proposal = await baseline!.PrepareAsync(sourcePath, sourceText, updateId, lifetime.Token);

            if (!string.Equals(sourceText, await File.ReadAllTextAsync(sourcePath, lifetime.Token), StringComparison.Ordinal))
                throw new InvalidOperationException("Source file changed on disk while compiling the EnC delta.");

            var apply = await client!.PostAsync<BridgePatchApplyResult>("/api/patch", proposal.Request, lifetime.Token);
            var committed = apply.Status is "Applied" or "AppliedWithHandlerWarnings";

            if (committed)
                baseline.Commit(proposal);

            var state = apply.Status switch
            {
                "Applied" => "applied",
                "AppliedWithHandlerWarnings" => "restart-required",
                "RestartRequired" => "restart-required",
                _ => "rejected"
            };

            var response = new BridgePatchCoordinatorResponse(
                committed, state, baseline.Generation, proposal.Request.MethodName, apply, apply.Error);
            SetStatus(response);
            return response;
        }
        catch (Exception exception)
        {
            return new(false, "rejected", baseline?.Generation ?? 0, null, null, exception.Message);
        }
        finally
        {
            applyGate.Release();
        }
    }

    private BridgePatchCoordinatorResponse Stop()
    {
        if (applyGate.CurrentCount == 0)
            return new(false, "busy", CurrentStatus().Generation, null, null, "Cannot stop while a hot patch is applying.");

        var response = new BridgePatchCoordinatorResponse(true, "stopping", CurrentStatus().Generation, null, null, null);
        SetStatus(response);
        Task.Run(CancelAfterDelayAsync);
        return response;
    }

    private async Task CancelAfterDelayAsync()
    {
        await Task.Delay(100);
        lifetime.Cancel();
    }

    private BridgePatchCoordinatorResponse CurrentStatus()
    {
        lock (statusGate)
            return status;
    }

    private void SetStatus(BridgePatchCoordinatorResponse next)
    {
        lock (statusGate)
            status = next;

        if (manifest == null)
            return;

        manifest = manifest with
        {
            ProcessId = Environment.ProcessId,
            Ready = next.State is not "starting" and not "failed" and not "stopped",
            Generation = next.Generation,
            State = next.State,
            Error = next.Error
        };
        BridgePatchCoordinatorPaths.WriteJsonFile(BridgePatchCoordinatorPaths.Manifest(discoveryDir, sessionId), manifest);
    }

    private void FailStartup(string manifestPath, string error)
    {
        var errorPath = BridgePatchCoordinatorPaths.Error(discoveryDir, sessionId);
        var dir = Path.GetDirectoryName(errorPath);

        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        File.WriteAllText(errorPath, error, Encoding.UTF8);

        var current = File.Exists(manifestPath)
            ? BridgePatchCoordinatorPaths.ReadJsonFile<BridgePatchCoordinatorManifest>(manifestPath)
            : new BridgePatchCoordinatorManifest(
                1, sessionId, "", Environment.ProcessId, DateTimeOffset.UtcNow, false, 0, "failed", null, error);

        BridgePatchCoordinatorPaths.WriteJsonFile(
            manifestPath, current with { Ready = false, State = "failed", Error = error });
    }
}
