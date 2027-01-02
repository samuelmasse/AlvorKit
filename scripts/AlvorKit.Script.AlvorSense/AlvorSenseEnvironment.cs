namespace AlvorKit;

/// <summary>Shared environment variables written by AlvorSense target launches.</summary>
internal static class AlvorSenseEnvironment
{
    /// <summary>Environment variable that puts AlvorKit windowing into headless agent mode.</summary>
    internal const string WindowingAgentVariable = "ALVORKIT_WINDOWING_AGENT";

    /// <summary>Environment variable that asks AlvorKit audio startup to avoid real audio output.</summary>
    internal const string AudioSilentVariable = "ALVORKIT_AUDIO_SILENT";

    /// <summary>Environment variable identifying the owning AlvorSense session.</summary>
    internal const string SessionIdVariable = "ALVORSENSE_SESSION_ID";

    /// <summary>Environment variable specifying the session's live-events JSONL log path.</summary>
    internal const string EventsLogVariable = "ALVORSENSE_EVENTS_LOG";

    /// <summary>Enabled value used for boolean AlvorSense environment switches.</summary>
    internal const string EnabledValue = "1";

    /// <summary>Disabled value used for boolean AlvorSense environment switches.</summary>
    internal const string DisabledValue = "0";
}
