namespace AlvorKit;

/// <summary>Result of extracting a time-bounded WAV clip from a media file.</summary>
internal readonly record struct VideoAudioExtractResult(
    string MediaPath,
    string OutputPath,
    double StartSeconds,
    double EndSeconds,
    int SampleRate,
    int Channels,
    long AudioFrames,
    double DurationSeconds);
