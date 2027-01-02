namespace AlvorKit;

/// <summary>Result payload returned by <c>POST /api/reload</c> and published on the SSE <c>reload</c> event.</summary>
/// <param name="Ok">Whether the reload compiled and loaded cleanly.</param>
/// <param name="Tier">Actual reload tier executed (<c>EnC</c>, <c>CollectibleAlc</c>, <c>Cached</c>, or <c>Error</c>).</param>
/// <param name="Assembly">Primary reloaded assembly name, if any.</param>
/// <param name="Files">Source file paths touched by this reload.</param>
/// <param name="DurationMs">Total reload duration in milliseconds.</param>
/// <param name="Generation">Active reload generation number after the operation.</param>
/// <param name="EncNote">Optional diagnostic explanation when Tier A EnC routed to Tier B.</param>
/// <param name="Error">Formatted error text when <paramref name="Ok"/> is <see langword="false"/>.</param>
/// <param name="TimestampUtc">UTC timestamp when this reload result was produced.</param>
public record WorkbenchReloadResult(
    bool Ok,
    string Tier,
    string? Assembly,
    string[] Files,
    double DurationMs,
    int Generation,
    string? EncNote,
    string? Error,
    DateTimeOffset TimestampUtc);
