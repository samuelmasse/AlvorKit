namespace AlvorKit;

/// <summary>Request payload for <c>POST /api/mount</c>.</summary>
/// <param name="Story">Target story identifier to mount.</param>
/// <param name="Viewport">Optional viewport specification such as <c>1280x720@1</c>.</param>
public record WorkbenchMountRequest(string? Story, string? Viewport);
