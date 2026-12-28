namespace AlvorKit;

/// <summary>Zero-allocation renderer for cached <see cref="UiRichTextRun"/> entries under active <see cref="UiDraw"/> clipping.</summary>
internal static class UiRichTextRenderer
{
    /// <summary>Draws cached text runs, underlines, and inline images through <paramref name="sprites"/>.</summary>
    internal static void Draw(
        SpriteBatchWriter sprites,
        UiRichTextSegment[] segments,
        List<UiRichTextRun> runs,
        Vec2 nodePosition,
        float scale,
        string? hoveredLink,
        Font defaultFont,
        int defaultFontSize,
        Vec4 defaultColor,
        Vec4 defaultHoverColor)
    {
        var safeScale = scale > 0f ? scale : 1f;

        for (var i = 0; i < runs.Count; i++)
        {
            var run = runs[i];
            var seg = segments[run.SegmentIndex];
            var pos = nodePosition + run.Offset;

            if (run.IsImage)
            {
                if (seg.Image == null)
                    continue;

                var subSize = seg.ImageSubSize.X > 0f && seg.ImageSubSize.Y > 0f
                    ? seg.ImageSubSize
                    : (Vec2)seg.Image.Size;
                sprites.Draw(seg.Image, pos, run.Size, seg.ImageSubPosition, subSize, seg.Style.Color ?? Vec4.One);
                continue;
            }

            var hovered = seg.LinkKey != null && hoveredLink != null
                && string.Equals(seg.LinkKey, hoveredLink, StringComparison.Ordinal);
            var color = hovered
                ? (seg.Style.HoverColor ?? defaultHoverColor)
                : (seg.Style.Color ?? defaultColor);
            var font = seg.Style.Font ?? defaultFont;
            var sizePx = Math.Max(1, (int)((seg.Style.FontSize > 0 ? seg.Style.FontSize : defaultFontSize) * safeScale));
            var textPos = (pos + (0f, run.Size.Y * 0.5f)) * safeScale;
            sprites.Write(font.Size(sizePx), seg.Text.AsSpan(run.TextStart, run.TextLength), textPos, color, safeScale, 0f);

            if (seg.Style.Underline && run.Size.X > 0f)
                sprites.Draw(pos + (0f, MathF.Max(0f, run.Size.Y - 1f)), (run.Size.X, 1f), color);
        }
    }
}
