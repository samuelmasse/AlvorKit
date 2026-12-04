namespace AlvorKit;

/// <summary>One contiguous video or audio anomaly range detected by <see cref="VideoAnomalyScanner"/>.</summary>
internal readonly record struct VideoAnomalySpan(
    string Kind,
    double StartSeconds,
    double EndSeconds,
    long Count,
    string? NearestMarker);
