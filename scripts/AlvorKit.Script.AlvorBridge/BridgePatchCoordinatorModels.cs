namespace AlvorKit;

/// <summary>Persisted coordinator process state for one active Bridge session.</summary>
internal record BridgePatchCoordinatorManifest(
    int SchemaVersion,
    string SessionId,
    string PipeName,
    int ProcessId,
    DateTimeOffset StartedUtc,
    bool Ready,
    int Generation,
    string State,
    string? ProjectPath,
    string? Error);

/// <summary>Named-pipe command sent by <c>alvor-bridge patch</c> to the detached Roslyn coordinator.</summary>
internal record BridgePatchCoordinatorRequest(string Operation, string? SourcePath, string? UpdateId);

/// <summary>Named-pipe response returned by the detached Roslyn coordinator.</summary>
internal record BridgePatchCoordinatorResponse(
    bool Ok,
    string State,
    int Generation,
    string? MethodName,
    BridgePatchApplyResult? Apply,
    string? Error);

/// <summary>Resolves per-session coordinator manifest, runtime-copy, and error log paths under the Bridge discovery root.</summary>
internal static class BridgePatchCoordinatorPaths
{
    /// <summary>Returns the root directory holding patch coordinator state for <paramref name="sessionId"/>.</summary>
    internal static string Root(string? discoveryDir, string sessionId)
    {
        var baseDir = string.IsNullOrWhiteSpace(discoveryDir)
            ? BridgeDiscovery.DefaultDirectory
            : Path.GetFullPath(discoveryDir);
        return Path.Join(baseDir, "patch", sessionId);
    }

    /// <summary>Returns the coordinator status manifest path.</summary>
    internal static string Manifest(string? discoveryDir, string sessionId) =>
        Path.Join(Root(discoveryDir, sessionId), "coordinator.json");

    /// <summary>Returns the isolated runtime copy directory so builds never lock the running coordinator.</summary>
    internal static string Runtime(string? discoveryDir, string sessionId) =>
        Path.Join(Root(discoveryDir, sessionId), "runtime");

    /// <summary>Returns the startup error diagnostic file path.</summary>
    internal static string Error(string? discoveryDir, string sessionId) =>
        Path.Join(Root(discoveryDir, sessionId), "error.txt");

    /// <summary>Atomically writes a UTF-8 JSON file.</summary>
    internal static void WriteJsonFile<T>(string path, T value)
    {
        var directory = Path.GetDirectoryName(path);

        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);

        var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(value, BridgeCliJson.Pretty), new UTF8Encoding(false));
        File.Move(temp, path, true);
    }

    /// <summary>Reads and deserializes a UTF-8 JSON file.</summary>
    internal static T ReadJsonFile<T>(string path) =>
        JsonSerializer.Deserialize<T>(File.ReadAllText(path, Encoding.UTF8), BridgeCliJson.Compact)
        ?? throw new InvalidOperationException($"Invalid JSON file: {path}");

    /// <summary>Writes one length-prefixed UTF-8 JSON frame onto <paramref name="stream"/>.</summary>
    internal static async Task WritePipeAsync<T>(Stream stream, T value, CancellationToken cancellationToken)
    {
        var payload = JsonSerializer.SerializeToUtf8Bytes(value, BridgeCliJson.Compact);
        var lengthBytes = BitConverter.GetBytes(payload.Length);
        await stream.WriteAsync(lengthBytes, cancellationToken);
        await stream.WriteAsync(payload, cancellationToken);
        await stream.FlushAsync(cancellationToken);
    }

    /// <summary>Reads one length-prefixed UTF-8 JSON frame from <paramref name="stream"/>.</summary>
    internal static async Task<T> ReadPipeAsync<T>(Stream stream, CancellationToken cancellationToken)
    {
        var lengthBytes = new byte[4];
        await stream.ReadExactlyAsync(lengthBytes, cancellationToken);
        var length = BitConverter.ToInt32(lengthBytes, 0);

        if (length <= 0 || length > 16 * 1024 * 1024)
            throw new InvalidDataException($"Invalid coordinator IPC frame length {length}.");

        var payload = new byte[length];
        await stream.ReadExactlyAsync(payload, cancellationToken);
        return JsonSerializer.Deserialize<T>(payload, BridgeCliJson.Compact)
            ?? throw new InvalidDataException("Empty coordinator IPC payload.");
    }
}
