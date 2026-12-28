namespace AlvorKit;

/// <summary>Text measuring and drawing helpers for <see cref="SpriteBatchWriter"/>.</summary>
public static partial class FontSpriteBatchExtensions
{
    /// <summary>Measures the visible width of a string without position snapping.</summary>
    public static float Measure(this SpriteBatchWriter sprites, FontSize fontSize, string text) =>
        Measure(sprites, fontSize, (ReadOnlySpan<char>)text, 0f);

    /// <summary>Measures the visible width of a string with optional position snapping.</summary>
    public static float Measure(this SpriteBatchWriter sprites, FontSize fontSize, string text, float snap) =>
        Measure(sprites, fontSize, (ReadOnlySpan<char>)text, snap);

    /// <summary>Measures the visible width of a character span without position snapping.</summary>
    public static float Measure(this SpriteBatchWriter sprites, FontSize fontSize, ReadOnlySpan<char> text) =>
        Measure(sprites, fontSize, text, 0f);

    /// <summary>Measures the visible width of a character span with optional position snapping.</summary>
    public static float Measure(this SpriteBatchWriter sprites, FontSize fontSize, ReadOnlySpan<char> text, float snap)
    {
        var pen = 0f;
        var lastX = 0f;
        var lastSize = 0f;
        var first = true;
        FontGlyphSlot? previous = null;

        foreach (var character in text.EnumerateRunes())
        {
            var slot = fontSize.GlyphSlot(character);

            if (previous != null)
                pen += fontSize.Kerning(previous, slot);

            var relativeX = pen + (first ? 0f : slot.Bearing.X);
            lastX = Snap(relativeX, snap);
            lastSize = slot.DisplaySize.X;
            pen += slot.Glyph.Advance;
            first = false;
            previous = slot;
        }

        return lastX + lastSize;
    }

    /// <summary>Measures the total horizontal pen advance (including trailing spaces and kerning) of a character span.</summary>
    public static float MeasureAdvance(this SpriteBatchWriter sprites, FontSize fontSize, ReadOnlySpan<char> text)
    {
        var pen = 0f;
        FontGlyphSlot? previous = null;

        foreach (var character in text.EnumerateRunes())
        {
            var slot = fontSize.GlyphSlot(character);

            if (previous != null)
                pen += fontSize.Kerning(previous, slot);

            pen += slot.Glyph.Advance;
            previous = slot;
        }

        return pen;
    }

    /// <summary>Snaps a value to the requested pixel interval.</summary>
    private static float Snap(float value, float snap) => snap > 0f ? MathF.Round(value / snap) * snap : value;
}
