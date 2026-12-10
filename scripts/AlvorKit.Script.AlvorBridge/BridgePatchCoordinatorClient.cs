namespace AlvorKit;

/// <summary>Starts, discovers, and communicates with the detached per-session Roslyn hot-patch coordinator.</summary>
[ExcludeFromCodeCoverage(Justification = "Coordinates a detached local helper process and named pipe.")]
internal static class BridgePatchCoordinatorClient
{
    /// <summary>Returns the running coordinator manifest for <paramref name="session"/>, starting one if not yet alive.</summary>
    internal static BridgePatchCoordinatorManifest EnsureStarted(
        BridgeSessionManifest session,
        string? discoveryDir)
    {
        var existing = TryGetRunning(session.SessionId, discoveryDir);

        if (existing != null)
            return existing;

        return Start(session, discoveryDir);
    }

    /// <summary>Spawns a detached coordinator process for <paramref name="session"/> and waits until it is ready.</summary>
    internal static BridgePatchCoordinatorManifest Start(BridgeSessionManifest session, string? discoveryDir)
    {
        var existing = TryGetRunning(session.SessionId, discoveryDir);

        if (existing != null)
            return existing;

        var manifestPath = BridgePatchCoordinatorPaths.Manifest(discoveryDir, session.SessionId);
        var pipeName = "avk-bp-" + Guid.NewGuid().ToString("N")[..16];
        var initial = new BridgePatchCoordinatorManifest(
            1, session.SessionId, pipeName, 0, DateTimeOffset.UtcNow, false, 0, "starting", null, null);
        BridgePatchCoordinatorPaths.WriteJsonFile(manifestPath, initial);

        var assembly = CopyRuntime(discoveryDir, session.SessionId);
        var start = new ProcessStartInfo("dotnet")
        {
            UseShellExecute = true,
            WindowStyle = ProcessWindowStyle.Hidden,
            WorkingDirectory = Directory.GetCurrentDirectory()
        };
        start.ArgumentList.Add(assembly);
        start.ArgumentList.Add("patch-host");
        start.ArgumentList.Add("--session");
        start.ArgumentList.Add(session.SessionId);

        if (!string.IsNullOrWhiteSpace(discoveryDir))
        {
            start.ArgumentList.Add("--discovery-dir");
            start.ArgumentList.Add(Path.GetFullPath(discoveryDir));
        }

        using var process = Process.Start(start)
            ?? throw new InvalidOperationException("Failed to start the AlvorBridge hot-patch coordinator.");

        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(60);

        while (DateTime.UtcNow < deadline)
        {
            if (File.Exists(manifestPath))
            {
                var current = BridgePatchCoordinatorPaths.ReadJsonFile<BridgePatchCoordinatorManifest>(manifestPath);

                if (current.Ready)
                    return current;

                if (current.State == "failed")
                    throw new InvalidOperationException(current.Error ?? "AlvorBridge hot-patch coordinator failed to start.");
            }

            if (process.HasExited)
                break;

            Thread.Sleep(50);
        }

        var errorPath = BridgePatchCoordinatorPaths.Error(discoveryDir, session.SessionId);
        var error = File.Exists(errorPath)
            ? File.ReadAllText(errorPath, Encoding.UTF8)
            : "Timed out waiting for the AlvorBridge hot-patch coordinator.";
        throw new InvalidOperationException(error);
    }

    /// <summary>Returns the manifest of an already-running coordinator for <paramref name="sessionId"/>, or null.</summary>
    internal static BridgePatchCoordinatorManifest? TryGetRunning(string sessionId, string? discoveryDir)
    {
        var manifestPath = BridgePatchCoordinatorPaths.Manifest(discoveryDir, sessionId);

        if (!File.Exists(manifestPath))
            return null;

        try
        {
            var manifest = BridgePatchCoordinatorPaths.ReadJsonFile<BridgePatchCoordinatorManifest>(manifestPath);
            return manifest.Ready && IsAlive(manifest.ProcessId) ? manifest : null;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>Sends one named-pipe request to <paramref name="manifest"/> and awaits its response.</summary>
    internal static async Task<BridgePatchCoordinatorResponse> SendAsync(
        BridgePatchCoordinatorManifest manifest,
        BridgePatchCoordinatorRequest request,
        CancellationToken cancellationToken)
    {
        if (!manifest.Ready || !IsAlive(manifest.ProcessId))
            throw new InvalidOperationException("The AlvorBridge hot-patch coordinator is not running.");

        await using var pipe = new NamedPipeClientStream(
            ".", manifest.PipeName, PipeDirection.InOut, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        await pipe.ConnectAsync(5_000, cancellationToken);
        await BridgePatchCoordinatorPaths.WritePipeAsync(pipe, request, cancellationToken);
        return await BridgePatchCoordinatorPaths.ReadPipeAsync<BridgePatchCoordinatorResponse>(pipe, cancellationToken);
    }

    private static string CopyRuntime(string? discoveryDir, string sessionId)
    {
        var sourceAssembly = typeof(BridgePatchCoordinatorClient).Assembly.Location;
        var sourceDir = Path.GetDirectoryName(sourceAssembly)!;
        var targetDir = BridgePatchCoordinatorPaths.Runtime(discoveryDir, sessionId);
        Directory.CreateDirectory(targetDir);

        foreach (var source in Directory.EnumerateFiles(sourceDir, "*", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(sourceDir, source);
            var target = Path.Combine(targetDir, relative);
            var targetParent = Path.GetDirectoryName(target);

            if (!string.IsNullOrEmpty(targetParent))
                Directory.CreateDirectory(targetParent);

            File.Copy(source, target, true);
        }

        return Path.Combine(targetDir, Path.GetFileName(sourceAssembly));
    }

    private static bool IsAlive(int processId)
    {
        if (processId <= 0)
            return false;

        try
        {
            using var process = Process.GetProcessById(processId);
            return !process.HasExited;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }
}
