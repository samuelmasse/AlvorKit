namespace AlvorKit;

/// <summary>Result of extracting one pixel-exact PNG frame.</summary>
internal readonly record struct VideoFrameExtractResult(
    string MediaPath,
    string OutputPath,
    long FrameIndex,
    double PtsSeconds,
    int Width,
    int Height,
    string? MatchedMarker);
