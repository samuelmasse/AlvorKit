namespace AlvorKit;

/// <summary>Wire-safe log entry captured from <c>Log</c> or host diagnostics.</summary>
/// <param name="Sequence">Monotonic process-wide sequence number.</param>
/// <param name="TimestampUtc">UTC timestamp captured when the entry was logged.</param>
/// <param name="Level">Severity level name (Fatal, Error, Warn, Info, Debug, Trace, None).</param>
/// <param name="LevelRank">Numeric severity rank where smaller numbers are more severe.</param>
/// <param name="File">Optional caller source file name or path.</param>
/// <param name="Line">Optional caller source line number.</param>
/// <param name="Message">Formatted text of the log entry.</param>
public record BridgeLogEntry(
    long Sequence,
    DateTimeOffset TimestampUtc,
    string Level,
    int LevelRank,
    string? File,
    int? Line,
    string Message);

/// <summary>Paginated slice of recent log entries returned by <c>GET /api/logs</c>.</summary>
/// <param name="LatestSequence">Newest log sequence recorded in the buffer.</param>
/// <param name="OldestSequence">Oldest log sequence still retained in the ring buffer.</param>
/// <param name="Capacity">Maximum number of log entries retained in memory.</param>
/// <param name="Entries">Filtered log entries ordered chronologically.</param>
public record BridgeLogPage(
    long LatestSequence,
    long OldestSequence,
    int Capacity,
    BridgeLogEntry[] Entries);

/// <summary>Thread-safe bounded ring buffer of published runtime logs with async wakeup for SSE listeners.</summary>
/// <param name="capacity">Maximum number of log entries retained in memory.</param>
internal class BridgeLogBuffer(int capacity)
{
    /// <summary>Default maximum number of retained log entries.</summary>
    internal const int DefaultCapacity = 1000;
    private const int DefaultLimit = 200;
    private const int MaxLimit = 1000;

    private readonly Lock gate = new();
    private readonly BridgeLogEntry[] ring = new BridgeLogEntry[ValidateCapacity(capacity)];
    private long latestSequence;
    private int count;
    private TaskCompletionSource signal = CreateSignal();

    /// <summary>Creates a log buffer with <see cref="DefaultCapacity"/>.</summary>
    internal BridgeLogBuffer() : this(DefaultCapacity) { }

    /// <summary>Appends one log entry to the ring buffer and wakes waiting SSE clients.</summary>
    internal void Record(DateTimeOffset timestampUtc, string level, string? file, int? line, string message)
    {
        var normalized = NormalizeLevel(level, out var rank);
        var shortFile = string.IsNullOrEmpty(file) ? null : Path.GetFileName(file);
        TaskCompletionSource previousSignal;

        lock (gate)
        {
            var seq = ++latestSequence;
            ring[(seq - 1) % ring.Length] = new(seq, timestampUtc, normalized, rank, shortFile, line, message);

            if (count < ring.Length)
                count++;

            previousSignal = signal;
            signal = CreateSignal();
        }

        previousSignal.TrySetResult();
    }

    /// <summary>Returns retained log entries strictly newer than <paramref name="sinceSequence"/> matching optional filters.</summary>
    internal BridgeLogPage Query(long sinceSequence, string? minLevel, string? search, int limit)
    {
        var effectiveLimit = limit <= 0 ? DefaultLimit : Math.Min(limit, MaxLimit);
        var maxRank = ParseMaxRank(minLevel);
        var hasSearch = !string.IsNullOrWhiteSpace(search);

        lock (gate)
        {
            if (count == 0)
                return new(0, 0, ring.Length, []);

            var oldest = latestSequence - count + 1;
            var start = Math.Max(oldest, sinceSequence + 1);

            if (start > latestSequence)
                return new(latestSequence, oldest, ring.Length, []);

            var matched = new List<BridgeLogEntry>();

            for (var seq = start; seq <= latestSequence; seq++)
            {
                var entry = ring[(seq - 1) % ring.Length];

                if (entry.LevelRank > maxRank)
                    continue;

                if (hasSearch
                    && !entry.Message.Contains(search!, StringComparison.OrdinalIgnoreCase)
                    && (entry.File == null || !entry.File.Contains(search!, StringComparison.OrdinalIgnoreCase)))
                {
                    continue;
                }

                matched.Add(entry);
            }

            if (matched.Count > effectiveLimit)
                matched.RemoveRange(0, matched.Count - effectiveLimit);

            return new(latestSequence, oldest, ring.Length, [.. matched]);
        }
    }

    /// <summary>Returns a task that completes as soon as a log entry newer than <paramref name="seenSequence"/> exists.</summary>
    internal Task GetChangeTask(long seenSequence)
    {
        lock (gate)
            return latestSequence > seenSequence ? Task.CompletedTask : signal.Task;
    }

    private static string NormalizeLevel(string level, out int rank)
    {
        if (level.Equals("Fatal", StringComparison.OrdinalIgnoreCase)) { rank = 1; return "Fatal"; }
        if (level.Equals("Error", StringComparison.OrdinalIgnoreCase)) { rank = 2; return "Error"; }
        if (level.Equals("Warn", StringComparison.OrdinalIgnoreCase) || level.Equals("Warning", StringComparison.OrdinalIgnoreCase))
        {
            rank = 3;
            return "Warn";
        }
        if (level.Equals("Info", StringComparison.OrdinalIgnoreCase)) { rank = 4; return "Info"; }
        if (level.Equals("Debug", StringComparison.OrdinalIgnoreCase)) { rank = 5; return "Debug"; }
        if (level.Equals("Trace", StringComparison.OrdinalIgnoreCase)) { rank = 6; return "Trace"; }
        rank = 4;
        return string.IsNullOrWhiteSpace(level) ? "Info" : level;
    }

    private static int ParseMaxRank(string? minLevel)
    {
        if (string.IsNullOrWhiteSpace(minLevel) || minLevel.Equals("All", StringComparison.OrdinalIgnoreCase))
            return int.MaxValue;

        NormalizeLevel(minLevel, out var rank);
        return rank;
    }

    private static int ValidateCapacity(int capacity) =>
        capacity > 0 ? capacity : throw new ArgumentOutOfRangeException(nameof(capacity), "Log capacity must be positive.");

    private static TaskCompletionSource CreateSignal() =>
        new(TaskCreationOptions.RunContinuationsAsynchronously);
}
