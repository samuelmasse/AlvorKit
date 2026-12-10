namespace AlvorKit;

/// <summary>Describes one formatted log entry delivered to observers after publication.</summary>
/// <param name="TimeUtc">UTC timestamp captured when the entry was logged.</param>
/// <param name="Level">Severity level assigned to the entry.</param>
/// <param name="File">Optional caller source file path captured at the log call site.</param>
/// <param name="Line">Optional caller source line number captured at the log call site.</param>
/// <param name="Message">Formatted text written for the entry.</param>
public readonly record struct LogPublishedEntry(
    DateTime TimeUtc,
    LogLevel Level,
    string? File,
    int? Line,
    string Message);
