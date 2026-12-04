namespace AlvorKit;

/// <summary>One frame-indexed sidecar event recorded alongside a captured video stream.</summary>
/// <param name="FrameIndex">Zero-based video frame index at the time of the event.</param>
/// <param name="PtsSeconds">Presentation timestamp in seconds of the video stream at the event.</param>
/// <param name="UpdateCount">Host simulation update count at the event.</param>
/// <param name="SimSeconds">Simulated host time in seconds at the event.</param>
/// <param name="Kind">Event category (for example <c>mark</c>, <c>milestone</c>, <c>death</c>, or <c>bsp</c>).</param>
/// <param name="Label">Human- and agent-readable event label.</param>
/// <param name="Data">Optional freeform or JSON-encoded payload for diagnostics.</param>
public readonly record struct VideoTimelineEvent(
    long FrameIndex,
    double PtsSeconds,
    int UpdateCount,
    double SimSeconds,
    string Kind,
    string Label,
    string? Data);
