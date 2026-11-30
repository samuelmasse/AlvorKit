namespace AlvorKit;

/// <summary>Packs glyph bitmaps into one atlas texture and repacks them through backend texture copies.</summary>
internal partial class FontAtlas : IDisposable
{
    private readonly FontContext context;
    private readonly List<FontGlyphSlot> slots = [];
    private FontTablet tablet;
    private int[] used;
    private int cursor;
    private bool packed;
    private bool full;

    /// <summary>Gets the atlas tablet holding current glyph pixels.</summary>
    internal FontTablet Tablet => tablet;

    /// <summary>Gets whether this atlas has already been repacked since the last glyph add.</summary>
    internal bool Packed => packed;

    /// <summary>Gets a mutable reference tracking whether a previous fitting attempt failed.</summary>
    internal ref bool Full => ref full;

    /// <summary>Creates an empty atlas.</summary>
    internal FontAtlas(FontContext context, TextureFilter magFilter)
    {
        this.context = context;
        tablet = new FontTablet(context.Graphics, magFilter);
        used = new int[tablet.Size];
    }

    /// <summary>Checks whether the glyph fits in the atlas using the current skyline.</summary>
    internal bool Fits(FontGlyph glyph)
    {
        var (_, y) = NextSlot(glyph);
        return y + (int)glyph.Box.Y <= tablet.Size;
    }

    /// <summary>Adds one rendered top-down glyph bitmap to the atlas.</summary>
    internal FontGlyphSlot Add(FontGlyph glyph, ReadOnlySpan<Vec4u8> pixels)
    {
        var (x, y) = NextSlot(glyph);
        Upload(glyph, pixels, x, y);
        Advance(glyph, x, y);
        packed = false;

        var slot = new FontGlyphSlot(glyph, tablet.Texture, ((uint)x, (uint)y));
        slots.Add(slot);
        return slot;
    }

    /// <summary>Deletes the current atlas tablet.</summary>
    public void Dispose() => tablet.Dispose();
}
