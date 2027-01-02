namespace AlvorKit;

/// <summary>Thin HTTP client communicating with a resident <see cref="WorkbenchServer"/> daemon with Tier C auto-restart.</summary>
public class WorkbenchDaemonClient : IDisposable
{
    private static readonly TimeSpan StartupTimeout = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan ShutdownWaitTimeout = TimeSpan.FromSeconds(5);

    private readonly WorkbenchManifest manifest;
    private readonly HttpClient http;

    /// <summary>Gets the discovery manifest for the connected daemon session.</summary>
    public WorkbenchManifest Manifest => manifest;

    /// <summary>Creates a client connected to <paramref name="manifest"/>.</summary>
    public WorkbenchDaemonClient(WorkbenchManifest manifest)
    {
        this.manifest = manifest;
        http = new()
        {
            BaseAddress = new(manifest.Url),
            Timeout = TimeSpan.FromMinutes(5),
        };
    }

    /// <summary>Ensures a live daemon matching the current base-ABI fingerprint is running, starting or restarting it if needed.</summary>
    public static async Task<WorkbenchDaemonClient> EnsureConnectedAsync(
        WorkbenchAppSpec spec,
        CancellationToken ct)
    {
        spec.ResolveGraph(out var projectPath, out _, out var projects);
        var manifestDir = spec.ManifestDirectory ?? WorkbenchManifestStore.DefaultDirectory;
        var localFingerprint = WorkbenchBaseFingerprint.ComputeCurrentProcess(projects);
        var existing = WorkbenchManifestStore.FindLiveForProject(manifestDir, projectPath);

        if (existing != null)
        {
            var matchesAbi = string.Equals(existing.BaseFingerprint, localFingerprint, StringComparison.Ordinal);

            if (matchesAbi && await IsResponsiveAsync(existing, ct))
                return new(existing);

            await ShutdownAndWaitAsync(existing, manifestDir, projectPath, ct);
        }

        SpawnDetachedDaemon();
        var fresh = await WaitForDaemonReadyAsync(manifestDir, projectPath, localFingerprint, ct);
        return new(fresh);
    }

    /// <summary>Connects to an already-running daemon for <paramref name="spec"/> without auto-starting one.</summary>
    public static async Task<WorkbenchDaemonClient?> TryConnectExistingAsync(
        WorkbenchAppSpec spec,
        CancellationToken ct)
    {
        spec.ResolveGraph(out var projectPath, out _, out _);
        var manifestDir = spec.ManifestDirectory ?? WorkbenchManifestStore.DefaultDirectory;
        var existing = WorkbenchManifestStore.FindLiveForProject(manifestDir, projectPath);

        if (existing == null || !await IsResponsiveAsync(existing, ct))
            return null;

        return new(existing);
    }

    /// <summary>Sends a <c>GET</c> request and deserializes the JSON response body.</summary>
    public async Task<T> GetAsync<T>(string path, CancellationToken ct)
    {
        using var response = await http.GetAsync(path, ct);
        var body = await response.Content.ReadAsStringAsync(ct);

        if (!response.IsSuccessStatusCode)
            throw new HttpRequestException($"GET {path} failed ({(int)response.StatusCode}): {body}");

        return JsonSerializer.Deserialize<T>(body, WorkbenchJson.Compact)
            ?? throw new InvalidDataException($"GET {path} returned an empty JSON body.");
    }

    /// <summary>Sends an authenticated <c>POST</c> request carrying <c>X-Workbench-Token</c> and returns the raw JSON body.</summary>
    public async Task<(HttpStatusCode StatusCode, string Body)> PostRawAsync<TRequest>(
        string path,
        TRequest payload,
        CancellationToken ct)
    {
        using var message = new HttpRequestMessage(HttpMethod.Post, path);
        message.Headers.Add(WorkbenchHttp.TokenHeaderName, manifest.Token);
        var json = JsonSerializer.Serialize(payload, WorkbenchJson.Compact);
        message.Content = new StringContent(json, Encoding.UTF8, "application/json");

        using var response = await http.SendAsync(message, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        return (response.StatusCode, body);
    }

    /// <summary>Sends an authenticated <c>POST</c> request and deserializes the JSON body into <typeparamref name="TResponse"/>.</summary>
    public async Task<TResponse> PostAsync<TRequest, TResponse>(
        string path,
        TRequest payload,
        CancellationToken ct)
    {
        var (status, body) = await PostRawAsync(path, payload, ct);

        if ((int)status >= 400)
            throw new HttpRequestException($"POST {path} failed ({(int)status}): {body}");

        return JsonSerializer.Deserialize<TResponse>(body, WorkbenchJson.Compact)
            ?? throw new InvalidDataException($"POST {path} returned an empty JSON body.");
    }

    /// <summary>Disposes the underlying HTTP client.</summary>
    public void Dispose() => http.Dispose();

    private static async Task<bool> IsResponsiveAsync(WorkbenchManifest manifest, CancellationToken ct)
    {
        try
        {
            using var probe = new HttpClient { BaseAddress = new(manifest.Url), Timeout = TimeSpan.FromSeconds(2) };
            using var response = await probe.GetAsync("/api/status", ct);
            return response.IsSuccessStatusCode;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            return false;
        }
    }

    private static async Task ShutdownAndWaitAsync(
        WorkbenchManifest existing,
        string manifestDir,
        string projectPath,
        CancellationToken ct)
    {
        try
        {
            using var client = new WorkbenchDaemonClient(existing);
            await client.PostRawAsync("/api/shutdown", new { }, ct);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
        }

        var deadline = Stopwatch.GetTimestamp() + (long)(ShutdownWaitTimeout.TotalSeconds * Stopwatch.Frequency);

        while (Stopwatch.GetTimestamp() < deadline && WorkbenchManifestStore.IsProcessAlive(existing.ProcessId))
            await Task.Delay(100, ct);

        var path = WorkbenchManifestStore.ManifestPathFor(manifestDir, projectPath);

        if (!WorkbenchManifestStore.IsProcessAlive(existing.ProcessId))
            WorkbenchManifestStore.Delete(path);
    }

    private static void SpawnDetachedDaemon()
    {
        var processPath = Environment.ProcessPath
            ?? throw new InvalidOperationException("Cannot determine current executable path to spawn workbench daemon.");
        var fileName = Path.GetFileNameWithoutExtension(processPath);
        var isDotnetHost = string.Equals(fileName, "dotnet", StringComparison.OrdinalIgnoreCase);

        List<string> args = [];

        if (isDotnetHost)
        {
            var entryDll = Assembly.GetEntryAssembly()?.Location
                ?? throw new InvalidOperationException("Cannot determine entry assembly DLL for dotnet daemon spawn.");
            args.Add(entryDll);
        }

        args.Add("daemon");
        Dictionary<string, string> env = new(StringComparer.OrdinalIgnoreCase)
        {
            ["ALVORKIT_AUDIO_SILENT"] = "1",
            ["DOTNET_MODIFIABLE_ASSEMBLIES"] = "debug",
        };

        if (!WorkbenchDetachedProcess.Start(processPath, args, Environment.CurrentDirectory, env))
            throw new InvalidOperationException($"Failed to start detached workbench daemon '{processPath}'.");
    }

    private static async Task<WorkbenchManifest> WaitForDaemonReadyAsync(
        string manifestDir,
        string projectPath,
        string expectedFingerprint,
        CancellationToken ct)
    {
        var start = Stopwatch.GetTimestamp();

        while (Stopwatch.GetElapsedTime(start) < StartupTimeout)
        {
            var candidate = WorkbenchManifestStore.FindLiveForProject(manifestDir, projectPath);

            if (candidate != null
                && string.Equals(candidate.BaseFingerprint, expectedFingerprint, StringComparison.Ordinal)
                && await IsResponsiveAsync(candidate, ct))
            {
                return candidate;
            }

            await Task.Delay(150, ct);
        }

        throw new TimeoutException(
            $"Timed out after {StartupTimeout.TotalSeconds:0}s waiting for the MenuWorkbench daemon to start.");
    }
}
