namespace AlvorKit;

/// <summary>Inspects bound <see cref="Font"/> instances and attached <see cref="UiRichTextHandle"/> blocks for missing glyphs.</summary>
internal static class BridgeEngineUiGlyphInspector
{
    private static readonly ConcurrentDictionary<Type, FieldInfo?> RichTextHandleFields = [];
    private static readonly FieldInfo? RichTextSegmentsField = FindField(typeof(UiRichTextHandle), typeof(UiRichTextSegment[]));
    private static readonly FieldInfo? RichTextLayoutField = typeof(UiRichTextHandle).GetField(
        "layout", BindingFlags.Instance | BindingFlags.NonPublic);
    private static readonly FieldInfo? RichTextDefaultFontField = RichTextLayoutField != null
        ? FindField(RichTextLayoutField.FieldType, typeof(Font))
        : null;
    private static readonly FieldInfo? RichTextDefaultSizeField = RichTextLayoutField != null
        ? FindField(RichTextLayoutField.FieldType, typeof(int))
        : null;

    /// <summary>Returns whether any non-control rune in <paramref name="text"/> is missing from <paramref name="font"/>.</summary>
    internal static bool HasMissingGlyph(Font font, int fontSizePx, ReadOnlySpan<char> text)
    {
        var bitmapAtlas = GetBitmapAtlas(font);

        if (bitmapAtlas != null)
        {
            var glyphs = GetBitmapGlyphs(bitmapAtlas);

            foreach (var rune in text.EnumerateRunes())
            {
                if (Rune.IsControl(rune))
                    continue;

                if (!glyphs.ContainsKey(rune))
                    return true;
            }

            return false;
        }

        var sizedFont = font.Size(fontSizePx);

        foreach (var rune in text.EnumerateRunes())
        {
            if (Rune.IsControl(rune))
                continue;

            var slot = sizedFont.GlyphSlot(rune);

            if (GetGlyphIndex(slot) == 0u)
                return true;
        }

        return false;
    }

    /// <summary>Inspects an attached <see cref="UiRichTextHandle"/> closure on <paramref name="ent"/> for missing glyphs.</summary>
    internal static bool HasMissingRichTextGlyph(Ent ent, float scale)
    {
        if (!ent.HasOnDrawFV || RichTextSegmentsField == null || RichTextLayoutField == null)
            return false;

        var onDraw = BridgeEngineUiDescriber.ResolveSafe(() => ent.OnDrawFV.Resolve(), null);
        var target = onDraw?.Target;

        if (target == null)
            return false;

        var handle = target as UiRichTextHandle;

        if (handle == null)
        {
            var handleField = RichTextHandleFields.GetOrAdd(
                target.GetType(), static t => FindField(t, typeof(UiRichTextHandle)));
            handle = handleField?.GetValue(target) as UiRichTextHandle;
        }

        if (handle == null)
            return false;

        if (RichTextSegmentsField.GetValue(handle) is not UiRichTextSegment[] segments || segments.Length == 0)
            return false;

        var layout = RichTextLayoutField.GetValue(handle);
        var defaultFont = layout != null ? RichTextDefaultFontField?.GetValue(layout) as Font : null;
        var defaultSize = layout != null && RichTextDefaultSizeField?.GetValue(layout) is int s ? s : 12;

        for (var i = 0; i < segments.Length; i++)
        {
            var seg = segments[i];

            if (seg.Kind != UiRichTextSegmentKind.Text || string.IsNullOrEmpty(seg.Text))
                continue;

            var font = seg.Style.Font ?? defaultFont;

            if (font == null)
                continue;

            var logicalSize = seg.Style.FontSize > 0 ? seg.Style.FontSize : defaultSize;
            var sizePx = Math.Max(1, (int)(logicalSize * scale));

            if (HasMissingGlyph(font, sizePx, seg.Text))
                return true;
        }

        return false;
    }

    private static FieldInfo? FindField(Type ownerType, Type fieldType)
    {
        const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        foreach (var field in ownerType.GetFields(Flags))
        {
            if (field.FieldType == fieldType)
                return field;
        }

        return null;
    }

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "bitmapAtlas")]
    private static extern ref BitmapFontAtlas? GetBitmapAtlas(Font font);

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "glyphs")]
    private static extern ref Dictionary<Rune, BitmapFontGlyph> GetBitmapGlyphs(BitmapFontAtlas atlas);

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "glyphIndex")]
    private static extern ref uint GetGlyphIndex(FontGlyphSlot slot);
}
