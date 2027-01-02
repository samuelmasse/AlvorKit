namespace AlvorKit;

/// <summary>SSE <c>frame</c> payload published whenever the workbench renders and captures a new frame.</summary>
/// <param name="FrameId">Frame identifier stored in history.</param>
/// <param name="Story">Mounted story identifier.</param>
/// <param name="Viewport">Formatted viewport specification.</param>
/// <param name="Scale">Active UI scale multiplier.</param>
/// <param name="Width">Captured width in pixels.</param>
/// <param name="Height">Captured height in pixels.</param>
/// <param name="ErrorCount">Audit error count.</param>
/// <param name="WarningCount">Audit warning count.</param>
/// <param name="TimestampUtc">UTC capture timestamp.</param>
public record WorkbenchFrameEvent(
    string FrameId,
    string Story,
    string Viewport,
    float Scale,
    int Width,
    int Height,
    int ErrorCount,
    int WarningCount,
    DateTimeOffset TimestampUtc);
