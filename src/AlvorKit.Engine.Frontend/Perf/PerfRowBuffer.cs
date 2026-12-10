namespace AlvorKit;

/// <summary>Zero-allocation pooled character buffer collecting game-contributed performance overlay rows and badges.</summary>
public class PerfRowBuffer
{
    /// <summary>Maximum number of custom telemetry rows retained per refresh cycle.</summary>
    public const int MaxRows = 8;

    private const int CharCapacity = 1024;
    private const int TooltipCapacity = 2048;
    private const int BadgeCapacity = 64;

    private readonly char[] chars = new char[CharCapacity];
    private readonly char[] tooltipChars = new char[TooltipCapacity];
    private readonly char[] badgeChars = new char[BadgeCapacity];
    private readonly RowSlice[] slices = new RowSlice[MaxRows];
    private readonly RowSlice[] tooltipSlices = new RowSlice[MaxRows];
    private int charLength;
    private int tooltipLength;
    private int badgeLength;
    private int rowCount;

    /// <summary>Gets the number of custom telemetry rows populated during the last refresh.</summary>
    public int RowCount => rowCount;

    /// <summary>Gets the optional short badge text shown in <see cref="PerfOverlayMode.Micro"/>.</summary>
    public ReadOnlySpan<char> Badge => badgeChars.AsSpan(0, badgeLength);

    /// <summary>Clears all rows, tooltips, and badge text while preserving preallocated storage.</summary>
    public void Clear()
    {
        charLength = 0;
        tooltipLength = 0;
        badgeLength = 0;
        rowCount = 0;
    }

    /// <summary>Sets the short badge text displayed in the micro FPS pill (truncated to buffer capacity if longer).</summary>
    public void SetBadge(ReadOnlySpan<char> text)
    {
        var len = Math.Min(text.Length, badgeChars.Length);
        text[..len].CopyTo(badgeChars);
        badgeLength = len;
    }

    /// <summary>Appends one formatted telemetry row without a tooltip.</summary>
    public void AddRow(ReadOnlySpan<char> text) => AddRow(text, []);

    /// <summary>Appends one formatted telemetry row and optional hover tooltip to the compact overlay.</summary>
    public void AddRow(ReadOnlySpan<char> text, ReadOnlySpan<char> tooltip)
    {
        if (rowCount >= MaxRows || text.IsEmpty)
            return;

        var remaining = chars.Length - charLength;

        if (remaining <= 0)
            return;

        var len = Math.Min(text.Length, remaining);
        text[..len].CopyTo(chars.AsSpan(charLength, len));
        slices[rowCount] = new(charLength, len);
        charLength += len;

        var tipRemaining = tooltipChars.Length - tooltipLength;

        if (!tooltip.IsEmpty && tipRemaining > 0)
        {
            var tipLen = Math.Min(tooltip.Length, tipRemaining);
            tooltip[..tipLen].CopyTo(tooltipChars.AsSpan(tooltipLength, tipLen));
            tooltipSlices[rowCount] = new(tooltipLength, tipLen);
            tooltipLength += tipLen;
        }
        else tooltipSlices[rowCount] = default;

        rowCount++;
    }

    /// <summary>Gets the text span for custom row <paramref name="index"/>, or empty if out of range.</summary>
    public ReadOnlySpan<char> GetRow(int index)
    {
        if ((uint)index >= (uint)rowCount)
            return [];

        var s = slices[index];
        return chars.AsSpan(s.Start, s.Length);
    }

    /// <summary>Gets the tooltip span for custom row <paramref name="index"/>, or empty if none was supplied.</summary>
    public ReadOnlySpan<char> GetTooltip(int index)
    {
        if ((uint)index >= (uint)rowCount)
            return [];

        var s = tooltipSlices[index];
        return s.Length > 0 ? tooltipChars.AsSpan(s.Start, s.Length) : [];
    }

    private readonly record struct RowSlice(int Start, int Length);
}

/// <summary>Scoped telemetry contributor that appends game-specific rows and micro-pill badges into <see cref="RootPerf"/>.</summary>
public interface IPerfSection
{
    /// <summary>Writes up-to-date game telemetry rows into <paramref name="rows"/> at the overlay's summary cadence.</summary>
    void WriteRows(PerfRowBuffer rows);
}
