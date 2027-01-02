namespace AlvorKit;

/// <summary>Per-tile summary produced during <c>POST /api/verify</c> or <c>POST /api/gallery</c>.</summary>
/// <param name="Story">Verified story identifier.</param>
/// <param name="Viewport">Formatted viewport specification.</param>
/// <param name="Width">Captured pixel width.</param>
/// <param name="Height">Captured pixel height.</param>
/// <param name="ErrorCount">Audit error diagnostic count.</param>
/// <param name="WarningCount">Audit warning diagnostic count.</param>
/// <param name="NodeCount">Total UI nodes audited.</param>
/// <param name="DurationMs">Elapsed tile mount, play, audit, and capture time in milliseconds.</param>
/// <param name="PngPath">Written clean PNG file path when <c>outDir</c> was requested, otherwise <see langword="null"/>.</param>
/// <param name="AnnotatedPngPath">Written diagnostic-annotated PNG path when issues were found, otherwise <see langword="null"/>.</param>
/// <param name="Audit">Full structured audit report for this tile.</param>
public record WorkbenchVerifyTileResult(
    string Story,
    string Viewport,
    int Width,
    int Height,
    int ErrorCount,
    int WarningCount,
    int NodeCount,
    double DurationMs,
    string? PngPath,
    string? AnnotatedPngPath,
    BridgeUiAuditReport Audit);
