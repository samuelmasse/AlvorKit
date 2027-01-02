namespace AlvorKit;

/// <summary>Crisp 5x7 ASCII bitmap font renderer writing directly into top-down RGBA8 buffers.</summary>
internal static class WorkbenchBitmapFont
{
    /// <summary>Glyph cell width in unscaled pixels.</summary>
    internal const int GlyphWidth = 5;
    /// <summary>Glyph cell height in unscaled pixels.</summary>
    internal const int GlyphHeight = 7;
    /// <summary>Horizontal advance per glyph in unscaled pixels.</summary>
    internal const int GlyphAdvance = 6;

    /// <summary>Measures pixel width of <paramref name="text"/> at integer <paramref name="scale"/>.</summary>
    internal static int MeasureWidth(ReadOnlySpan<char> text, int scale)
    {
        if (text.IsEmpty)
            return 0;

        return (text.Length * GlyphAdvance - 1) * Math.Max(1, scale);
    }

    /// <summary>Draws <paramref name="text"/> into top-down RGBA8 buffer <paramref name="rgba"/>.</summary>
    internal static void DrawText(
        Span<byte> rgba,
        int width,
        int height,
        int x,
        int y,
        ReadOnlySpan<char> text,
        Vec4u8 color,
        int scale)
    {
        var s = Math.Max(1, scale);
        var cursorX = x;

        for (var i = 0; i < text.Length; i++)
        {
            var packed = GetGlyphBits(text[i]);
            DrawGlyph(rgba, width, height, cursorX, y, packed, color, s);
            cursorX += GlyphAdvance * s;
        }
    }

    private static void DrawGlyph(
        Span<byte> rgba,
        int width,
        int height,
        int originX,
        int originY,
        ulong bits,
        Vec4u8 color,
        int scale)
    {
        for (var row = 0; row < GlyphHeight; row++)
        {
            var rowMask = (byte)((bits >> ((GlyphHeight - 1 - row) * 5)) & 0b11111UL);

            for (var col = 0; col < GlyphWidth; col++)
            {
                if (((rowMask >> (GlyphWidth - 1 - col)) & 1) == 0)
                    continue;

                var px0 = originX + col * scale;
                var py0 = originY + row * scale;

                for (var sy = 0; sy < scale; sy++)
                {
                    var py = py0 + sy;

                    if ((uint)py >= (uint)height)
                        continue;

                    var rowOffset = py * width * 4;

                    for (var sx = 0; sx < scale; sx++)
                    {
                        var px = px0 + sx;

                        if ((uint)px >= (uint)width)
                            continue;

                        var idx = rowOffset + px * 4;
                        rgba[idx] = color.X;
                        rgba[idx + 1] = color.Y;
                        rgba[idx + 2] = color.Z;
                        rgba[idx + 3] = color.W;
                    }
                }
            }
        }
    }

    private static ulong Pack(byte r0, byte r1, byte r2, byte r3, byte r4, byte r5, byte r6) =>
        ((ulong)r0 << 30) | ((ulong)r1 << 25) | ((ulong)r2 << 20) | ((ulong)r3 << 15)
        | ((ulong)r4 << 10) | ((ulong)r5 << 5) | r6;

    private static ulong GetGlyphBits(char ch) => ch switch
    {
        ' ' => 0UL,
        '!' => Pack(0b00100, 0b00100, 0b00100, 0b00100, 0b00100, 0b00000, 0b00100),
        '#' => Pack(0b01010, 0b01010, 0b11111, 0b01010, 0b11111, 0b01010, 0b01010),
        '%' => Pack(0b11001, 0b11010, 0b00100, 0b00100, 0b01011, 0b10011, 0b00000),
        '(' => Pack(0b00010, 0b00100, 0b01000, 0b01000, 0b01000, 0b00100, 0b00010),
        ')' => Pack(0b01000, 0b00100, 0b00010, 0b00010, 0b00010, 0b00100, 0b01000),
        '+' => Pack(0b00000, 0b00100, 0b00100, 0b11111, 0b00100, 0b00100, 0b00000),
        ',' => Pack(0b00000, 0b00000, 0b00000, 0b00000, 0b00100, 0b00100, 0b01000),
        '-' => Pack(0b00000, 0b00000, 0b00000, 0b11111, 0b00000, 0b00000, 0b00000),
        '.' => Pack(0b00000, 0b00000, 0b00000, 0b00000, 0b00000, 0b01100, 0b01100),
        '/' => Pack(0b00001, 0b00010, 0b00010, 0b00100, 0b01000, 0b01000, 0b10000),
        ':' => Pack(0b00000, 0b00100, 0b00100, 0b00000, 0b00100, 0b00100, 0b00000),
        '@' => Pack(0b01110, 0b10001, 0b10111, 0b10101, 0b10110, 0b10000, 0b01110),
        '[' => Pack(0b01110, 0b01000, 0b01000, 0b01000, 0b01000, 0b01000, 0b01110),
        ']' => Pack(0b01110, 0b00010, 0b00010, 0b00010, 0b00010, 0b00010, 0b01110),
        '_' => Pack(0b00000, 0b00000, 0b00000, 0b00000, 0b00000, 0b00000, 0b11111),
        '|' => Pack(0b00100, 0b00100, 0b00100, 0b00100, 0b00100, 0b00100, 0b00100),
        '0' => Pack(0b01110, 0b10001, 0b10011, 0b10101, 0b11001, 0b10001, 0b01110),
        '1' => Pack(0b00100, 0b01100, 0b00100, 0b00100, 0b00100, 0b00100, 0b01110),
        '2' => Pack(0b01110, 0b10001, 0b00001, 0b00010, 0b00100, 0b01000, 0b11111),
        '3' => Pack(0b11110, 0b00001, 0b00001, 0b01110, 0b00001, 0b00001, 0b11110),
        '4' => Pack(0b00010, 0b00110, 0b01010, 0b10010, 0b11111, 0b00010, 0b00010),
        '5' => Pack(0b11111, 0b10000, 0b11110, 0b00001, 0b00001, 0b10001, 0b01110),
        '6' => Pack(0b00110, 0b01000, 0b10000, 0b11110, 0b10001, 0b10001, 0b01110),
        '7' => Pack(0b11111, 0b00001, 0b00010, 0b00100, 0b01000, 0b01000, 0b01000),
        '8' => Pack(0b01110, 0b10001, 0b10001, 0b01110, 0b10001, 0b10001, 0b01110),
        '9' => Pack(0b01110, 0b10001, 0b10001, 0b01111, 0b00001, 0b00010, 0b01100),
        'A' => Pack(0b01110, 0b10001, 0b10001, 0b11111, 0b10001, 0b10001, 0b10001),
        'B' => Pack(0b11110, 0b10001, 0b10001, 0b11110, 0b10001, 0b10001, 0b11110),
        'C' => Pack(0b01110, 0b10001, 0b10000, 0b10000, 0b10000, 0b10001, 0b01110),
        'D' => Pack(0b11100, 0b10010, 0b10001, 0b10001, 0b10001, 0b10010, 0b11100),
        'E' => Pack(0b11111, 0b10000, 0b10000, 0b11110, 0b10000, 0b10000, 0b11111),
        'F' => Pack(0b11111, 0b10000, 0b10000, 0b11110, 0b10000, 0b10000, 0b10000),
        'G' => Pack(0b01110, 0b10001, 0b10000, 0b10111, 0b10001, 0b10001, 0b01110),
        'H' => Pack(0b10001, 0b10001, 0b10001, 0b11111, 0b10001, 0b10001, 0b10001),
        'I' => Pack(0b01110, 0b00100, 0b00100, 0b00100, 0b00100, 0b00100, 0b01110),
        'J' => Pack(0b00111, 0b00010, 0b00010, 0b00010, 0b10010, 0b10010, 0b01100),
        'K' => Pack(0b10001, 0b10010, 0b10100, 0b11000, 0b10100, 0b10010, 0b10001),
        'L' => Pack(0b10000, 0b10000, 0b10000, 0b10000, 0b10000, 0b10000, 0b11111),
        'M' => Pack(0b10001, 0b11011, 0b10101, 0b10101, 0b10001, 0b10001, 0b10001),
        'N' => Pack(0b10001, 0b11001, 0b10101, 0b10011, 0b10001, 0b10001, 0b10001),
        'O' => Pack(0b01110, 0b10001, 0b10001, 0b10001, 0b10001, 0b10001, 0b01110),
        'P' => Pack(0b11110, 0b10001, 0b10001, 0b11110, 0b10000, 0b10000, 0b10000),
        'Q' => Pack(0b01110, 0b10001, 0b10001, 0b10001, 0b10101, 0b10010, 0b01101),
        'R' => Pack(0b11110, 0b10001, 0b10001, 0b11110, 0b10100, 0b10010, 0b10001),
        'S' => Pack(0b01111, 0b10000, 0b10000, 0b01110, 0b00001, 0b00001, 0b11110),
        'T' => Pack(0b11111, 0b00100, 0b00100, 0b00100, 0b00100, 0b00100, 0b00100),
        'U' => Pack(0b10001, 0b10001, 0b10001, 0b10001, 0b10001, 0b10001, 0b01110),
        'V' => Pack(0b10001, 0b10001, 0b10001, 0b10001, 0b10001, 0b01010, 0b00100),
        'W' => Pack(0b10001, 0b10001, 0b10001, 0b10101, 0b10101, 0b11011, 0b10001),
        'X' => Pack(0b10001, 0b10001, 0b01010, 0b00100, 0b01010, 0b10001, 0b10001),
        'Y' => Pack(0b10001, 0b10001, 0b01010, 0b00100, 0b00100, 0b00100, 0b00100),
        'Z' => Pack(0b11111, 0b00001, 0b00010, 0b00100, 0b01000, 0b10000, 0b11111),
        'a' => Pack(0b00000, 0b00000, 0b01110, 0b00001, 0b01111, 0b10001, 0b01111),
        'b' => Pack(0b10000, 0b10000, 0b11110, 0b10001, 0b10001, 0b10001, 0b11110),
        'c' => Pack(0b00000, 0b00000, 0b01110, 0b10000, 0b10000, 0b10001, 0b01110),
        'd' => Pack(0b00001, 0b00001, 0b01111, 0b10001, 0b10001, 0b10001, 0b01111),
        'e' => Pack(0b00000, 0b00000, 0b01110, 0b10001, 0b11111, 0b10000, 0b01110),
        'f' => Pack(0b00110, 0b01001, 0b01000, 0b11100, 0b01000, 0b01000, 0b01000),
        'g' => Pack(0b00000, 0b01111, 0b10001, 0b01111, 0b00001, 0b10001, 0b01110),
        'h' => Pack(0b10000, 0b10000, 0b10110, 0b11001, 0b10001, 0b10001, 0b10001),
        'i' => Pack(0b00100, 0b00000, 0b01100, 0b00100, 0b00100, 0b00100, 0b01110),
        'j' => Pack(0b00010, 0b00000, 0b00110, 0b00010, 0b00010, 0b10010, 0b01100),
        'k' => Pack(0b10000, 0b10000, 0b10010, 0b10100, 0b11000, 0b10100, 0b10010),
        'l' => Pack(0b01100, 0b00100, 0b00100, 0b00100, 0b00100, 0b00100, 0b01110),
        'm' => Pack(0b00000, 0b00000, 0b11010, 0b10101, 0b10101, 0b10101, 0b10001),
        'n' => Pack(0b00000, 0b00000, 0b10110, 0b11001, 0b10001, 0b10001, 0b10001),
        'o' => Pack(0b00000, 0b00000, 0b01110, 0b10001, 0b10001, 0b10001, 0b01110),
        'p' => Pack(0b00000, 0b00000, 0b11110, 0b10001, 0b11110, 0b10000, 0b10000),
        'q' => Pack(0b00000, 0b00000, 0b01111, 0b10001, 0b01111, 0b00001, 0b00001),
        'r' => Pack(0b00000, 0b00000, 0b10110, 0b11001, 0b10000, 0b10000, 0b10000),
        's' => Pack(0b00000, 0b00000, 0b01110, 0b10000, 0b01110, 0b00001, 0b11110),
        't' => Pack(0b01000, 0b01000, 0b11100, 0b01000, 0b01000, 0b01001, 0b00110),
        'u' => Pack(0b00000, 0b00000, 0b10001, 0b10001, 0b10001, 0b10011, 0b01101),
        'v' => Pack(0b00000, 0b00000, 0b10001, 0b10001, 0b10001, 0b01010, 0b00100),
        'w' => Pack(0b00000, 0b00000, 0b10001, 0b10001, 0b10101, 0b10101, 0b01010),
        'x' => Pack(0b00000, 0b00000, 0b10001, 0b01010, 0b00100, 0b01010, 0b10001),
        'y' => Pack(0b00000, 0b00000, 0b10001, 0b10001, 0b01111, 0b00001, 0b01110),
        'z' => Pack(0b00000, 0b00000, 0b11111, 0b00010, 0b00100, 0b01000, 0b11111),
        _ => Pack(0b01110, 0b10001, 0b00010, 0b00100, 0b00100, 0b00000, 0b00100),
    };
}
