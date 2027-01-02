namespace AlvorKit;

/// <summary>Global discovery manifest written for each active AlvorSense session so dashboards can discover it.</summary>
/// <param name="SessionId">Stable session id matching the session directory.</param>
/// <param name="Name">Human-readable name derived from the launched project or assembly.</param>
/// <param name="RepoRoot">Repository root directory inferred from the session working directory.</param>
/// <param name="SessionDir">Full path to the session artifact directory.</param>
/// <param name="ProcessId">Background host process id when available.</param>
/// <param name="StartedUtc">UTC timestamp when the session became ready.</param>
/// <param name="EventsLogPath">Full path to the session's live-events JSONL log.</param>
/// <param name="LatestScreenshotPath">Optional full path to the most recent screenshot captured in the session.</param>
internal record AlvorSenseDiscoveryManifest(
    string SessionId,
    string Name,
    string RepoRoot,
    string SessionDir,
    int? ProcessId,
    DateTimeOffset StartedUtc,
    string EventsLogPath,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? LatestScreenshotPath);
