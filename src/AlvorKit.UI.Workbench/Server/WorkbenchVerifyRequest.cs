namespace AlvorKit;

/// <summary>Request payload for <c>POST /api/verify</c>.</summary>
/// <param name="Stories">Optional story glob expressions (e.g. <c>NewWorld/*</c>); defaults to all stories.</param>
/// <param name="Viewports">Optional viewport specs (e.g. <c>1280x720@1</c>); defaults to host presets.</param>
/// <param name="ReloadProjects">Optional project paths or assembly names to hot-reload before verifying.</param>
/// <param name="OutDir">Optional output directory for per-tile PNGs, contact sheet, and audit JSON.</param>
/// <param name="ContactSheetPath">Optional explicit output path for the stitched contact sheet PNG.</param>
/// <param name="AuditJsonPath">Optional explicit output path for the combined audit JSON summary.</param>
public record WorkbenchVerifyRequest(
    string[]? Stories,
    string[]? Viewports,
    string[]? ReloadProjects,
    string? OutDir,
    string? ContactSheetPath,
    string? AuditJsonPath);
