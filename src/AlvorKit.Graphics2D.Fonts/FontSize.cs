namespace AlvorKit;

/// <summary>Loads and caches glyphs for one pixel size of a FreeType or bitmap-atlas <see cref="Font"/>.</summary>
public unsafe class FontSize
{
    private readonly Ft? ft;
    private readonly FontFace? face;
    private readonly FontAtlasList? atlases;
    private readonly BitmapFontAtlas? bitmapAtlas;
    private readonly int size;
    private readonly FontSizeMetrics metrics;
    private readonly Dictionary<Rune, FontGlyphSlot> slots = [];
    private readonly Dictionary<ulong, float> kernings = [];

    /// <summary>Gets the requested pixel height.</summary>
    public int Size => size;

    /// <summary>Gets font-wide metrics for this pixel size.</summary>
    public FontSizeMetrics Metrics => metrics;

    /// <summary>Creates a FreeType font-size cache and captures size metrics.</summary>
    internal FontSize(Ft ft, FontFace face, FontAtlasList atlases, int size)
    {
        this.ft = ft;
        this.face = face;
        this.atlases = atlases;
        this.size = size;

        FontFreeType.Require(ft, nameof(Ft.SetPixelSizes), ft.SetPixelSizes(face.Pointer, 0, (uint)size));
        var ftMetrics = face.Pointer->Size->Metrics;
        metrics = new FontSizeMetrics(
            FontFreeType.Pixel26Dot6(ftMetrics.Ascender),
            FontFreeType.Pixel26Dot6(ftMetrics.Descender),
            FontFreeType.Pixel26Dot6(ftMetrics.Height));
    }

    /// <summary>Creates a bitmap-atlas font-size cache scaled from the atlas native height to <paramref name="size"/>.</summary>
    internal FontSize(BitmapFontAtlas bitmapAtlas, int size)
    {
        if (size <= 0)
            throw new ArgumentOutOfRangeException(nameof(size), "Font size must be positive.");

        this.bitmapAtlas = bitmapAtlas;
        this.size = size;
        var ratio = (float)size / bitmapAtlas.NativeSize;
        var source = bitmapAtlas.Metrics;
        metrics = new FontSizeMetrics(source.Ascender * ratio, source.Descender * ratio, source.Height * ratio);
    }

    /// <summary>Gets or creates an atlas slot for one Unicode scalar.</summary>
    public FontGlyphSlot GlyphSlot(Rune character)
    {
        if (slots.TryGetValue(character, out var cached))
            return cached;

        var slot = bitmapAtlas != null
            ? CreateBitmapGlyphSlot(character)
            : CreateFreeTypeGlyphSlot(character);
        slots.Add(character, slot);
        return slot;
    }

    /// <summary>Gets the horizontal kerning adjustment between two glyph slots in pixels.</summary>
    public float Kerning(FontGlyphSlot left, FontGlyphSlot right)
    {
        if (bitmapAtlas != null)
            return bitmapAtlas.GetKerning(left.Glyph.Char, right.Glyph.Char) * ((float)size / bitmapAtlas.NativeSize);

        if (left.GlyphIndex == 0 || right.GlyphIndex == 0)
            return 0f;

        var key = ((ulong)left.GlyphIndex << 32) | right.GlyphIndex;

        if (kernings.TryGetValue(key, out var cached))
            return cached;

        FontFreeType.Require(
            ft!,
            nameof(Ft.GetKerning),
            ft!.GetKerning(face!.Pointer, left.GlyphIndex, right.GlyphIndex, FtKerningMode.KerningDefault, out var kerning));
        var value = FontFreeType.Pixel26Dot6(kerning.X);
        kernings.Add(key, value);
        return value;
    }

    private FontGlyphSlot CreateBitmapGlyphSlot(Rune character)
    {
        var atlas = bitmapAtlas!;

        if (!atlas.TryGetGlyph(character, out var bg))
        {
            var emptyGlyph = new FontGlyph(character, size, Vec2u.Zero, Vec2i.Zero, 0f);
            return new FontGlyphSlot(emptyGlyph, atlas.Textures[0], Vec2.Zero, Vec2.Zero, Vec2.Zero, Vec2.Zero);
        }

        var ratio = (float)size / atlas.NativeSize;
        var displaySize = bg.SubSize * ratio;
        var bearing = bg.Bearing * ratio;
        var advance = bg.Advance * ratio;
        var glyph = new FontGlyph(
            character,
            size,
            ((uint)MathF.Max(0f, MathF.Round(displaySize.X)), (uint)MathF.Max(0f, MathF.Round(displaySize.Y))),
            ((int)MathF.Round(bearing.X), (int)MathF.Round(bearing.Y)),
            advance);
        return new FontGlyphSlot(glyph, atlas.Textures[bg.TextureIndex], bg.SubPosition, bg.SubSize, displaySize, bearing);
    }

    private FontGlyphSlot CreateFreeTypeGlyphSlot(Rune character)
    {
        FontFreeType.Require(ft!, nameof(Ft.SetPixelSizes), ft!.SetPixelSizes(face!.Pointer, 0, (uint)size));
        var glyphIndex = ft.GetCharIndex(face.Pointer, character);
        FontFreeType.Require(ft, nameof(Ft.LoadGlyph), ft.LoadGlyph(face.Pointer, glyphIndex, FtLoadFlags.Render));

        var slot = CreateGlyphSlot(character, *face.Pointer->Glyph);
        slot.GlyphIndex = glyphIndex;
        return slot;
    }

    private FontGlyphSlot CreateGlyphSlot(Rune character, FtGlyphSlotRec glyphSlot)
    {
        var bitmap = glyphSlot.Bitmap;
        var width = (int)bitmap.Width;
        var height = (int)bitmap.Rows;
        var pixels = ReadPixels(bitmap, width, height);
        var glyph = new FontGlyph(
            character,
            size,
            ((uint)width, (uint)height),
            (glyphSlot.BitmapLeft, glyphSlot.BitmapTop),
            FontFreeType.Pixel26Dot6(glyphSlot.Advance.X));
        return atlases!.FindFitting(glyph).Add(glyph, pixels);
    }

    private static Vec4u8[] ReadPixels(FtBitmap bitmap, int width, int height)
    {
        var pixels = new Vec4u8[width * height];

        if (bitmap.Buffer == 0)
            return pixels;

        switch ((FtPixelMode)bitmap.PixelMode)
        {
            case FtPixelMode.PixelModeGray:
                ReadGrayPixels(bitmap, width, height, pixels);
                break;
            case FtPixelMode.PixelModeMono:
                ReadMonochromePixels(bitmap, width, height, pixels);
                break;
            default:
                throw new FontException($"Unsupported FreeType pixel mode '{(FtPixelMode)bitmap.PixelMode}'.");
        }

        return pixels;
    }

    private static void ReadGrayPixels(FtBitmap bitmap, int width, int height, Span<Vec4u8> pixels)
    {
        for (var y = 0; y < height; y++)
        {
            var row = RowPointer(bitmap, y, height);

            for (var x = 0; x < width; x++)
            {
                var value = Marshal.ReadByte(row, x);
                pixels[(y * width) + x] = (byte.MaxValue, byte.MaxValue, byte.MaxValue, value);
            }
        }
    }

    private static void ReadMonochromePixels(FtBitmap bitmap, int width, int height, Span<Vec4u8> pixels)
    {
        for (var y = 0; y < height; y++)
        {
            var row = RowPointer(bitmap, y, height);

            for (var x = 0; x < width; x++)
            {
                var source = Marshal.ReadByte(row, x >> 3);
                var mask = 0b1000_0000 >> (x & 0b111);
                var value = (source & mask) != 0 ? byte.MaxValue : byte.MinValue;
                pixels[(y * width) + x] = (byte.MaxValue, byte.MaxValue, byte.MaxValue, value);
            }
        }
    }

    private static nint RowPointer(FtBitmap bitmap, int y, int height)
    {
        var pitch = bitmap.Pitch;
        return pitch >= 0 ? bitmap.Buffer + (y * pitch) : bitmap.Buffer + ((height - 1 - y) * -pitch);
    }
}
