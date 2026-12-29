namespace AlvorKit;

/// <summary>Configuration options for the MiniAudio packaged native verification gate.</summary>
internal record MiniAudioVerifyConfig
{
    /// <summary>Gets the optional override path to the Vorbis test fixture (<c>tone.ogg</c>).</summary>
    [ConfigOption("Path to the Vorbis test fixture (defaults to tone.ogg beside the executable).")]
    public string? TonePath { get; init; }
}
