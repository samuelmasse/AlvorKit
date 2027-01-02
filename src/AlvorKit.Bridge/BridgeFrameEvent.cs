namespace AlvorKit;

/// <summary>Live SSE <c>frame</c> event payload notifying subscribers that a fresh framebuffer snapshot is ready.</summary>
/// <param name="FrameNumber">Monotonic host frame counter or revision number.</param>
/// <param name="Width">Framebuffer width in physical pixels.</param>
/// <param name="Height">Framebuffer height in physical pixels.</param>
/// <param name="Story">Optional workbench story identifier currently rendered.</param>
/// <param name="TimestampUtc">UTC timestamp when the frame completed.</param>
public record BridgeFrameEvent(
    long FrameNumber,
    int Width,
    int Height,
    string? Story,
    DateTimeOffset TimestampUtc);
