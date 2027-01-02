namespace AlvorKit;

/// <summary>Request payload for <c>POST /api/reload</c>.</summary>
/// <param name="Projects">Optional project paths or assembly names to reload; omitted reloads any changed projects.</param>
public record WorkbenchReloadRequest(string[]? Projects);
