namespace AlvorKit;

/// <summary>Request payload for <c>POST /api/gallery</c>.</summary>
/// <param name="Viewports">Optional viewport specs to sweep across all reference gallery stories.</param>
/// <param name="OutDir">Optional output directory for PNGs, contact sheet, and audit JSON.</param>
public record WorkbenchGalleryRequest(string[]? Viewports, string? OutDir);
