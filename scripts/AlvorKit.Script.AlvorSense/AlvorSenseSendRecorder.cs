namespace AlvorKit;

/// <summary>Records send-batch summaries and latest screenshot paths without altering CLI response JSON.</summary>
internal static class AlvorSenseSendRecorder
{
    private const string ScreenshotCommand = "screenshot";

    private static readonly UTF8Encoding Utf8NoBom = new(false);

    /// <summary>Updates discovery metadata and appends a batch summary event using the default discovery root.</summary>
    internal static void Record(
        string sessionDir,
        string sessionId,
        string[] commands,
        AlvorSenseResponse response) =>
        Record(sessionDir, sessionId, commands, response, AlvorSensePaths.DiscoveryRoot());

    /// <summary>Updates discovery metadata and appends a batch summary event using an explicit discovery root.</summary>
    internal static void Record(
        string sessionDir,
        string sessionId,
        string[] commands,
        AlvorSenseResponse response,
        string discoveryRoot)
    {
        var manifest = TryLoadManifest(sessionDir);
        var workingDirectory = manifest != null && !string.IsNullOrWhiteSpace(manifest.WorkingDirectory)
            ? manifest.WorkingDirectory
            : Directory.GetCurrentDirectory();
        var latestScreenshot = ExtractLatestScreenshotPath(commands, workingDirectory);

        if (latestScreenshot != null && (response.Ok || File.Exists(latestScreenshot)))
            AlvorSenseDiscoveryStore.TryUpdateLatestScreenshot(discoveryRoot, sessionId, latestScreenshot);

        if (Directory.Exists(sessionDir))
            AppendBatchEvent(ResolveEventsLogPath(manifest, sessionDir), response, latestScreenshot);

        if (response.ProcessExited)
            AlvorSenseDiscoveryStore.Remove(discoveryRoot, sessionId);
    }

    /// <summary>Extracts and resolves the final <c>screenshot &lt;path&gt;</c> path from a command batch.</summary>
    internal static string? ExtractLatestScreenshotPath(IReadOnlyList<string> commands, string workingDirectory)
    {
        for (var i = commands.Count - 1; i >= 0; i--)
        {
            var trimmed = commands[i].Trim();

            if (trimmed.Length <= ScreenshotCommand.Length)
                continue;

            if (!trimmed.StartsWith(ScreenshotCommand, StringComparison.OrdinalIgnoreCase) ||
                !char.IsWhiteSpace(trimmed[ScreenshotCommand.Length]))
            {
                continue;
            }

            var rawPath = Unquote(trimmed[(ScreenshotCommand.Length + 1)..].Trim());

            if (string.IsNullOrWhiteSpace(rawPath))
                continue;

            return Path.GetFullPath(rawPath, workingDirectory);
        }

        return null;
    }

    private static AlvorSenseSessionManifest? TryLoadManifest(string sessionDir)
    {
        var manifestPath = AlvorSensePaths.Manifest(sessionDir);

        if (!File.Exists(manifestPath))
            return null;

        try
        {
            return AlvorSenseJson.Load<AlvorSenseSessionManifest>(manifestPath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException)
        {
            return null;
        }
    }

    private static string ResolveEventsLogPath(AlvorSenseSessionManifest? manifest, string sessionDir)
    {
        if (manifest != null && !string.IsNullOrWhiteSpace(manifest.EventsLogPath))
            return Path.GetFullPath(manifest.EventsLogPath);

        return Path.GetFullPath(AlvorSensePaths.LiveEvents(sessionDir));
    }

    private static void AppendBatchEvent(string eventsLogPath, AlvorSenseResponse response, string? latestScreenshot)
    {
        var label = response.Ok
            ? string.Format(CultureInfo.InvariantCulture, "{0} command(s) ok", response.CommandCount)
            : string.Format(
                CultureInfo.InvariantCulture,
                "{0} command(s) failed{1}",
                response.CommandCount,
                string.IsNullOrWhiteSpace(response.Error) ? string.Empty : ": " + response.Error);
        var buffer = new ArrayBufferWriter<byte>();

        using (var writer = new Utf8JsonWriter(buffer))
        {
            writer.WriteStartObject();
            writer.WriteString("kind", "batch");
            writer.WriteString("label", label);

            if (latestScreenshot != null)
                writer.WriteString("path", latestScreenshot);

            writer.WriteString("timestampUtc", DateTimeOffset.UtcNow);
            writer.WriteEndObject();
        }

        buffer.Write(Utf8NoBom.GetBytes("\n"));

        try
        {
            var directory = Path.GetDirectoryName(Path.GetFullPath(eventsLogPath));

            if (!string.IsNullOrWhiteSpace(directory))
                Directory.CreateDirectory(directory);

            using var stream = new FileStream(
                eventsLogPath,
                FileMode.Append,
                FileAccess.Write,
                FileShare.ReadWrite | FileShare.Delete);
            stream.Write(buffer.WrittenSpan);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }

    private static string Unquote(string value)
    {
        if (value.Length >= 2 &&
            ((value[0] == '"' && value[^1] == '"') || (value[0] == '\'' && value[^1] == '\'')))
        {
            return value[1..^1];
        }

        return value;
    }
}
