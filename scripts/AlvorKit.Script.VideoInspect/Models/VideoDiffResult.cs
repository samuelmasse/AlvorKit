namespace AlvorKit;

/// <summary>Exact pixel comparison result between two decoded video frames.</summary>
internal readonly record struct VideoDiffResult(
    string MediaA,
    string MediaB,
    long FrameIndex,
    int Width,
    int Height,
    bool ExactMatch,
    long ChangedPixels,
    int MaxChannelDelta,
    double MeanAbsoluteError,
    double PsnrDb,
    string? HeatmapPath);
