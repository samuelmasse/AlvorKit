namespace AlvorKit;

/// <summary>Appends structured JSONL live events to an optional session log and forwards them to a registered sink.</summary>
internal class AgentWindowLiveEventLog(string? sessionId, string? logPath)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };
    private static readonly UTF8Encoding Utf8NoBom = new(false);
    private readonly Lock gate = new();
    private string? sessionId = NormalizeOptional(sessionId);
    private string? logPath = NormalizeOptional(logPath);
    private IAgentLiveEventSink? sink;

    internal string? SessionId => sessionId;
    internal string? LogPath => logPath;
    internal IAgentLiveEventSink? Sink => sink;

    /// <summary>Creates a live-event dispatcher initialized from the process AlvorSense environment variables.</summary>
    internal AgentWindowLiveEventLog()
        : this(
            Environment.GetEnvironmentVariable(AgentGlfwWindowHost.SessionIdEnvironmentVariable),
            Environment.GetEnvironmentVariable(AgentGlfwWindowHost.EventsLogEnvironmentVariable))
    {
    }

    /// <summary>Registers or clears the in-process live-event sink.</summary>
    internal void SetSink(IAgentLiveEventSink? value) => sink = value;

    /// <summary>Overrides the session id and JSONL log path for deterministic tests.</summary>
    internal void Configure(string? newSessionId, string? newLogPath)
    {
        lock (gate)
        {
            sessionId = NormalizeOptional(newSessionId);
            logPath = NormalizeOptional(newLogPath);
        }
    }

    /// <summary>Appends the event to the configured JSONL log file and forwards it to the registered sink.</summary>
    internal void Publish(AgentLiveEvent liveEvent)
    {
        AppendToLog(liveEvent);
        var activeSink = sink;

        if (activeSink != null)
            activeSink.Publish(liveEvent);
    }

    private void AppendToLog(AgentLiveEvent liveEvent)
    {
        string? targetPath;

        lock (gate)
            targetPath = logPath;

        if (targetPath == null)
            return;

        var line = JsonSerializer.Serialize(liveEvent, JsonOptions) + "\n";
        var bytes = Utf8NoBom.GetBytes(line);

        lock (gate)
        {
            var directory = Path.GetDirectoryName(Path.GetFullPath(targetPath));

            if (!string.IsNullOrWhiteSpace(directory))
                Directory.CreateDirectory(directory);

            using var stream = new FileStream(
                targetPath,
                FileMode.Append,
                FileAccess.Write,
                FileShare.ReadWrite | FileShare.Delete);
            stream.Write(bytes, 0, bytes.Length);
        }
    }

    private static string? NormalizeOptional(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
