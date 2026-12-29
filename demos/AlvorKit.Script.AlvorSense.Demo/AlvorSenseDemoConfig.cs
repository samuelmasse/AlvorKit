namespace AlvorKit;

/// <summary>Startup configuration for the AlvorSense visual automation demo game.</summary>
internal record AlvorSenseDemoConfig
{
    /// <summary>Gets the optional file path where the demo writes its JSON completion result.</summary>
    [ConfigOption("Optional path to write the JSON completion result.")]
    public string? ResultPath { get; init; }
}
