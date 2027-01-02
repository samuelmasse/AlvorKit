namespace AlvorKit;

/// <summary>Aggregate result payload returned by <c>POST /api/verify</c> and <c>POST /api/gallery</c>.</summary>
/// <param name="Ok">Whether the verify sweep ran cleanly and recorded zero audit errors.</param>
/// <param name="RunId">Unique run identifier addressing <c>/api/verify/{runId}/contact-sheet.png</c>.</param>
/// <param name="TotalTiles">Total story × viewport tiles verified.</param>
/// <param name="ErrorCount">Sum of audit errors across all verified tiles.</param>
/// <param name="WarningCount">Sum of audit warnings across all verified tiles.</param>
/// <param name="DurationMs">Total sweep elapsed time in milliseconds.</param>
/// <param name="ContactSheetUrl">Relative URL serving the cached contact sheet PNG, when composed.</param>
/// <param name="ContactSheetPath">Written contact sheet file path on disk, when requested.</param>
/// <param name="AuditJsonPath">Written combined audit JSON path on disk, when requested.</param>
/// <param name="Tiles">Per-tile verification results in execution order.</param>
/// <param name="Error">Top-level failure message if the sweep aborted early.</param>
/// <param name="TimestampUtc">UTC timestamp when this verification result was produced.</param>
public record WorkbenchVerifyResult(
    bool Ok,
    string RunId,
    int TotalTiles,
    int ErrorCount,
    int WarningCount,
    double DurationMs,
    string? ContactSheetUrl,
    string? ContactSheetPath,
    string? AuditJsonPath,
    WorkbenchVerifyTileResult[] Tiles,
    string? Error,
    DateTimeOffset TimestampUtc);
