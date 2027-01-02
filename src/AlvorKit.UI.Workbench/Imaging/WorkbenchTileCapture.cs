namespace AlvorKit;

/// <summary>Captured RGBA image and audit summary for one story/viewport tile in a workbench contact sheet.</summary>
/// <param name="StoryId">Identifier of the captured menu story.</param>
/// <param name="ViewportSpec">Formatted viewport specification such as <c>1280x720@1.0</c>.</param>
/// <param name="Width">Width of <paramref name="Rgba"/> in pixels.</param>
/// <param name="Height">Height of <paramref name="Rgba"/> in pixels.</param>
/// <param name="Rgba">Top-down tightly packed RGBA8 pixel buffer (<c>Width * Height * 4</c> bytes).</param>
/// <param name="ErrorCount">Audit error diagnostic count for this tile.</param>
/// <param name="WarningCount">Audit warning diagnostic count for this tile.</param>
/// <param name="DurationMs">Total mount, play, audit, and capture duration in milliseconds.</param>
public record WorkbenchTileCapture(
    string StoryId,
    string ViewportSpec,
    int Width,
    int Height,
    byte[] Rgba,
    int ErrorCount,
    int WarningCount,
    double DurationMs);
