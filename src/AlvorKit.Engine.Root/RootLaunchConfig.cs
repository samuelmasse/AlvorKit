namespace AlvorKit;

/// <summary>Root-scope startup configuration shared across AlvorKit applications.</summary>
[Root]
public record RootLaunchConfig
{
    /// <summary>Gets the minimum log severity emitted by the application.</summary>
    [ConfigOption("Minimum log level (Trace, Debug, Info, Warn, Error).")]
    public LogLevel LogLevel { get; init; } = LogLevel.Info;
}
