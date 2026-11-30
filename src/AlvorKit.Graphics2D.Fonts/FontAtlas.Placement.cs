namespace AlvorKit;

internal partial class FontAtlas
{
    /// <summary>Finds the next skyline slot for a glyph without mutating the atlas.</summary>
    private (int X, int Y) NextSlot(FontGlyph glyph)
    {
        var width = (int)glyph.Box.X;
        var x = cursor;

        if (cursor + width > tablet.Size)
            x = 0;

        var y = 0;

        for (var dx = 0; dx < width; dx++)
            y = Math.Max(y, used[x + dx]);

        return (x, y);
    }

    /// <summary>Marks the atlas skyline region consumed by a glyph.</summary>
    private void Advance(FontGlyph glyph, int x, int y)
    {
        var width = (int)glyph.Box.X;

        for (var dx = 0; dx < width; dx++)
            used[x + dx] = y + (int)glyph.Box.Y + 1;

        cursor = x + width + 1;
    }

    /// <summary>Uploads a top-down glyph bitmap into its top-left-origin atlas slot.</summary>
    private void Upload(FontGlyph glyph, ReadOnlySpan<Vec4u8> pixels, int x, int y)
    {
        if (glyph.Box.X == 0 || glyph.Box.Y == 0)
            return;

        tablet.Texture.UploadRegion(((uint)x, (uint)y), glyph.Box, pixels);
    }
}
