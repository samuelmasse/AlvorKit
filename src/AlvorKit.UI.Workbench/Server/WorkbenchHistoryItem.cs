namespace AlvorKit;

/// <summary>Metadata entry for one retained frame in <c>GET /api/history</c>.</summary>
/// <param name="FrameId">Unique frame identifier addressable at <c>/api/history/{frameId}.png</c>.</param>
/// <param name="Story">Mounted story identifier when the frame was captured.</param>
/// <param name="Viewport">Formatted viewport specification such as <c>1280x720@1.0</c>.</param>
/// <param name="Scale">UI pixel scale active when the frame was captured.</param>
/// <param name="Width">Captured PNG width in pixels.</param>
/// <param name="Height">Captured PNG height in pixels.</param>
/// <param name="ErrorCount">Audit error count for this frame.</param>
/// <param name="WarningCount">Audit warning count for this frame.</param>
/// <param name="TimestampUtc">UTC capture timestamp.</param>
/// <param name="Url">Relative HTTP path fetching this frame's PNG image.</param>
public record WorkbenchHistoryItem(
    string FrameId,
    string Story,
    string Viewport,
    float Scale,
    int Width,
    int Height,
    int ErrorCount,
    int WarningCount,
    DateTimeOffset TimestampUtc,
    string Url);
