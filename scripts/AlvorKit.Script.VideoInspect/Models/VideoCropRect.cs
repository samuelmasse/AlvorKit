namespace AlvorKit;

/// <summary>Pixel rectangle parsed from <c>x,y,w,h</c> CLI syntax.</summary>
internal readonly record struct VideoCropRect(Vec2i Origin, Vec2i Size)
{
    /// <summary>Parses a four-integer <c>x,y,w,h</c> crop specification.</summary>
    internal static VideoCropRect Parse(string value)
    {
        var parts = value.Split(',', StringSplitOptions.TrimEntries);

        if (parts.Length != 4 ||
            !int.TryParse(parts[0], CultureInfo.InvariantCulture, out var x) ||
            !int.TryParse(parts[1], CultureInfo.InvariantCulture, out var y) ||
            !int.TryParse(parts[2], CultureInfo.InvariantCulture, out var w) ||
            !int.TryParse(parts[3], CultureInfo.InvariantCulture, out var h))
            throw new ArgumentException($"Invalid crop '{value}'. Expected 'x,y,w,h'.");

        return new((x, y), (w, h));
    }
}
