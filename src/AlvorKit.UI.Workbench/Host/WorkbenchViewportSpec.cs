namespace AlvorKit;

/// <summary>Parsed physical viewport dimensions and UI scale factor such as <c>1920x1080@1.5</c>.</summary>
/// <param name="Width">Physical canvas width in pixels.</param>
/// <param name="Height">Physical canvas height in pixels.</param>
/// <param name="Scale">UI pixels-per-logical-unit scale factor.</param>
public readonly record struct WorkbenchViewportSpec(int Width, int Height, float Scale)
{
    /// <summary>Default 720p viewport at 1.0x UI scale.</summary>
    public static readonly WorkbenchViewportSpec Hd720 = new(1280, 720, 1f);
    /// <summary>Default 900p viewport at 1.0x UI scale.</summary>
    public static readonly WorkbenchViewportSpec Hd900 = new(1600, 900, 1f);
    /// <summary>Default 1080p viewport at 1.5x UI scale.</summary>
    public static readonly WorkbenchViewportSpec Fhd1080Scale15 = new(1920, 1080, 1.5f);
    /// <summary>Default 4K viewport at 2.0x UI scale.</summary>
    public static readonly WorkbenchViewportSpec Uhd4KScale2 = new(3840, 2160, 2f);

    /// <summary>Standard preset list shown in <c>--watch</c> chrome.</summary>
    public static readonly WorkbenchViewportSpec[] WatchPresets = [Hd720, Hd900, Fhd1080Scale15, Uhd4KScale2];

    /// <summary>Standard default viewport sweep used by <c>verify</c> and <c>gallery</c>.</summary>
    public static readonly string[] DefaultSweepSpecs = ["1280x720@1", "1600x900@1", "1920x1080@1.5"];

    /// <summary>Gets the canonical formatted spec string such as <c>1280x720@1.0</c>.</summary>
    public string Canonical => string.Format(CultureInfo.InvariantCulture, "{0}x{1}@{2:0.0##}", Width, Height, Scale);

    /// <summary>Gets the physical canvas size as an unsigned 2D vector.</summary>
    public Vec2u CanvasSize => new((uint)Width, (uint)Height);

    /// <summary>Parses a viewport specification like <c>1280x720</c>, <c>1600x900@1</c>, or <c>1920x1080@1.5</c>.</summary>
    public static WorkbenchViewportSpec Parse(string spec)
    {
        if (TryParse(spec, out var parsed))
            return parsed;

        throw new FormatException($"Invalid viewport spec '{spec}'. Expected '<width>x<height>[@<scale>]', e.g. '1920x1080@1.5'.");
    }

    /// <summary>Attempts to parse a viewport specification string.</summary>
    public static bool TryParse(string? spec, out WorkbenchViewportSpec result)
    {
        result = default;

        if (string.IsNullOrWhiteSpace(spec))
            return false;

        var trimmed = spec.Trim();
        var atIndex = trimmed.IndexOf('@');
        var dimsPart = atIndex >= 0 ? trimmed[..atIndex] : trimmed;
        var scalePart = atIndex >= 0 ? trimmed[(atIndex + 1)..] : null;
        var sepIndex = dimsPart.IndexOfAny(['x', 'X', '×']);

        if (sepIndex <= 0 || sepIndex >= dimsPart.Length - 1)
            return false;

        if (!int.TryParse(dimsPart[..sepIndex], NumberStyles.Integer, CultureInfo.InvariantCulture, out var width)
            || !int.TryParse(dimsPart[(sepIndex + 1)..], NumberStyles.Integer, CultureInfo.InvariantCulture, out var height)
            || width < 64 || height < 64)
            return false;

        var scale = 1f;

        if (scalePart != null)
        {
            if (scalePart.EndsWith('x') || scalePart.EndsWith('X'))
                scalePart = scalePart[..^1];

            if (!float.TryParse(scalePart, NumberStyles.Float, CultureInfo.InvariantCulture, out scale)
                || !float.IsFinite(scale) || scale <= 0f)
                return false;
        }

        result = new(width, height, scale);
        return true;
    }

    /// <summary>Parses a comma-separated list of viewport specs, falling back to <paramref name="fallback"/> when empty.</summary>
    public static WorkbenchViewportSpec[] ParseList(string[]? specs, string[] fallback)
    {
        var source = specs is { Length: > 0 } ? specs : fallback;
        List<WorkbenchViewportSpec> parsed = [];

        for (var i = 0; i < source.Length; i++)
        {
            var tokens = source[i].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

            for (var t = 0; t < tokens.Length; t++)
                parsed.Add(Parse(tokens[t]));
        }

        return parsed.Count > 0 ? [.. parsed] : [Hd720];
    }

    /// <inheritdoc />
    public override string ToString() => Canonical;
}
