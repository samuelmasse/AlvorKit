namespace AlvorKit;

internal partial class FontAtlas
{
    /// <summary>Rebuilds the atlas in descending glyph-height order when that layout fits.</summary>
    internal void Pack()
    {
        full = false;
        packed = true;

        if (!CanPack())
            return;

        var ordered = OrderedSlots();
        var scratch = context.ScratchTablet;
        var regions = new List<TextureCopyRegion>(ordered.Count);
        used = new int[scratch.Size];
        cursor = 0;

        foreach (var slot in ordered)
        {
            var (x, y) = NextSlot(slot.Glyph);
            Vec2u destination = ((uint)x, (uint)y);

            if (slot.Glyph.Box.X > 0 && slot.Glyph.Box.Y > 0)
                regions.Add(new(slot.Position, destination, slot.Glyph.Box));

            Advance(slot.Glyph, x, y);
            slot.Texture = scratch.Texture;
            slot.Position = destination;
        }

        if (regions.Count == 0)
            return;

        context.Graphics.CopyTextureRegions(tablet.Texture.Backend, scratch.Texture.Backend, CollectionsMarshal.AsSpan(regions));
        scratch.SetMagFilter(tablet.MagFilter);
        (tablet, context.ScratchTablet) = (scratch, tablet);
    }

    /// <summary>Checks whether the descending-height layout fits without changing current placement.</summary>
    private bool CanPack()
    {
        var previousCursor = cursor;
        var previousUsed = used;
        used = new int[tablet.Size];
        cursor = 0;

        var canPack = true;

        foreach (var slot in OrderedSlots())
        {
            var (x, y) = NextSlot(slot.Glyph);
            Advance(slot.Glyph, x, y);

            if (y + (int)slot.Glyph.Box.Y <= tablet.Size)
                continue;

            canPack = false;
            break;
        }

        cursor = previousCursor;
        used = previousUsed;
        return canPack;
    }

    /// <summary>Copies slots into descending glyph-height order.</summary>
    private List<FontGlyphSlot> OrderedSlots()
    {
        var ordered = new List<FontGlyphSlot>(slots);
        ordered.Sort(static (left, right) => right.Glyph.Box.Y.CompareTo(left.Glyph.Box.Y));
        return ordered;
    }
}
