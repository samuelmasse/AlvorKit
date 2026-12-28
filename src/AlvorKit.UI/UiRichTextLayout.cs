namespace AlvorKit;

/// <summary>Cached word-wrapping, inline-image layout, and link hit-testing engine for <see cref="UiRichText"/>.</summary>
internal class UiRichTextLayout(
    Font defaultFont,
    int defaultFontSize,
    Vec4 defaultColor,
    Vec4 defaultHoverColor,
    TextLineAlignment alignment)
{
    private readonly List<UiRichTextRun> runs = [];
    private readonly List<LinkHitbox> hitboxes = [];
    private CacheKey cacheKey;

    internal float ContentHeight => cacheKey.ContentHeight;

    /// <summary>Rebuilds cached runs and link hitboxes only when revision, width, or scale changes.</summary>
    internal void EnsureLayout(SpriteBatchWriter sprites, UiRichTextSegment[] segments, int revision, float availableWidth, float scale)
    {
        var safeScale = scale > 0f ? scale : 1f;
        var widthKey = MathF.Max(0f, availableWidth);

        if (cacheKey.Valid && cacheKey.Revision == revision && cacheKey.Width == widthKey && cacheKey.Scale == safeScale)
            return;

        runs.Clear();
        hitboxes.Clear();

        var defaultLineHeight = defaultFont.Size(Math.Max(1, (int)(defaultFontSize * safeScale))).Metrics.Height / safeScale;
        var ctx = new LayoutContext(sprites, segments, widthKey, safeScale, defaultLineHeight);
        var cursor = new LineCursor { LineHeight = defaultLineHeight };

        for (var i = 0; i < segments.Length; i++)
        {
            var seg = segments[i];

            if (seg.Kind == UiRichTextSegmentKind.LineBreak)
                FlushLine(ctx, ref cursor);
            else if (seg.Kind == UiRichTextSegmentKind.Image)
                LayoutImage(ctx, i, seg, ref cursor);
            else LayoutText(ctx, i, seg, ref cursor);
        }

        if (cursor.RunStart < runs.Count || cursor.HasLineContent)
            FlushLine(ctx, ref cursor);

        cacheKey = new(true, revision, widthKey, safeScale, cursor.Y);
    }

    /// <summary>Returns the link key whose hitbox contains <paramref name="localPoint"/>, or null when none.</summary>
    internal string? HitTestLink(Vec2 localPoint)
    {
        for (var i = 0; i < hitboxes.Count; i++)
        {
            if (hitboxes[i].Bounds.ContainsInclusive(localPoint))
                return hitboxes[i].LinkKey;
        }

        return null;
    }

    /// <summary>Draws cached runs directly through <paramref name="sprites"/>, inheriting active <see cref="UiDraw"/> clipping.</summary>
    internal void Draw(SpriteBatchWriter sprites, UiRichTextSegment[] segments, Vec2 nodePosition, float scale, string? hoveredLink) =>
        UiRichTextRenderer.Draw(
            sprites, segments, runs, nodePosition, scale, hoveredLink,
            defaultFont, defaultFontSize, defaultColor, defaultHoverColor);

    private void LayoutImage(in LayoutContext ctx, int segmentIndex, UiRichTextSegment seg, ref LineCursor cursor)
    {
        if (seg.Image == null)
            return;

        var size = seg.ImageSize.X > 0f && seg.ImageSize.Y > 0f ? seg.ImageSize : (Vec2)seg.Image.Size;

        if (ctx.MaxWidth > 0f && cursor.X > 0f && cursor.X + size.X > ctx.MaxWidth)
            FlushLine(ctx, ref cursor);

        runs.Add(new(segmentIndex, 0, 0, (cursor.X, 0f), size, true));
        cursor.X += size.X;
        cursor.LineHeight = MathF.Max(cursor.LineHeight, size.Y);
        cursor.HasLineContent = true;
    }

    private void LayoutText(in LayoutContext ctx, int segmentIndex, UiRichTextSegment seg, ref LineCursor cursor)
    {
        if (string.IsNullOrEmpty(seg.Text))
            return;

        var font = seg.Style.Font ?? defaultFont;
        var sizePx = Math.Max(1, (int)((seg.Style.FontSize > 0 ? seg.Style.FontSize : defaultFontSize) * ctx.Scale));
        var sizedFont = font.Size(sizePx);
        var segHeight = sizedFont.Metrics.Height / ctx.Scale;
        var text = seg.Text.AsSpan();
        var index = 0;

        while (index < text.Length)
        {
            if (text[index] == '\r' || text[index] == '\n')
            {
                if (text[index] == '\r' && index + 1 < text.Length && text[index + 1] == '\n')
                    index += 2;
                else index++;

                FlushLine(ctx, ref cursor);
                continue;
            }

            var tokenStart = index;
            var tokenEnd = NextTokenEnd(text, index);
            index = tokenEnd;

            if (cursor.X == 0f && tokenStart < tokenEnd && text[tokenStart] == ' ')
            {
                while (tokenStart < tokenEnd && text[tokenStart] == ' ')
                    tokenStart++;

                if (tokenStart >= tokenEnd)
                    continue;
            }

            PlaceToken(ctx, segmentIndex, sizedFont, segHeight, text, tokenStart, tokenEnd, ref cursor);
        }
    }

    private void PlaceToken(
        in LayoutContext ctx, int segmentIndex, FontSize sizedFont, float segHeight,
        ReadOnlySpan<char> text, int tokenStart, int tokenEnd, ref LineCursor cursor)
    {
        var token = text[tokenStart..tokenEnd];
        var visibleWidth = ctx.Sprites.Measure(sizedFont, token) / ctx.Scale;
        var advanceWidth = ctx.Sprites.MeasureAdvance(sizedFont, token) / ctx.Scale;

        if (ctx.MaxWidth > 0f && cursor.X > 0f && cursor.X + visibleWidth > ctx.MaxWidth)
        {
            FlushLine(ctx, ref cursor);

            while (tokenStart < tokenEnd && text[tokenStart] == ' ')
                tokenStart++;

            if (tokenStart >= tokenEnd)
                return;

            token = text[tokenStart..tokenEnd];
            visibleWidth = ctx.Sprites.Measure(sizedFont, token) / ctx.Scale;
            advanceWidth = ctx.Sprites.MeasureAdvance(sizedFont, token) / ctx.Scale;
        }

        if (ctx.MaxWidth > 0f && cursor.X == 0f && visibleWidth > ctx.MaxWidth && token.Length > 1)
        {
            var split = tokenStart + 1;

            while (split < tokenEnd && ctx.Sprites.Measure(sizedFont, text[tokenStart..split]) / ctx.Scale <= ctx.MaxWidth)
                split++;

            if (split > tokenStart + 1 && ctx.Sprites.Measure(sizedFont, text[tokenStart..split]) / ctx.Scale > ctx.MaxWidth)
                split--;

            var pieceWidth = ctx.Sprites.MeasureAdvance(sizedFont, text[tokenStart..split]) / ctx.Scale;
            AppendTextRun(segmentIndex, tokenStart, split - tokenStart, pieceWidth, segHeight, ref cursor);
            FlushLine(ctx, ref cursor);
            PlaceToken(ctx, segmentIndex, sizedFont, segHeight, text, split, tokenEnd, ref cursor);
            return;
        }

        AppendTextRun(segmentIndex, tokenStart, tokenEnd - tokenStart, MathF.Max(visibleWidth, advanceWidth), segHeight, ref cursor);
    }

    private void AppendTextRun(int segmentIndex, int start, int length, float width, float height, ref LineCursor cursor)
    {
        if (runs.Count > cursor.RunStart)
        {
            var last = runs[^1];

            if (!last.IsImage && last.SegmentIndex == segmentIndex && last.TextStart + last.TextLength == start)
            {
                var mergedSize = new Vec2(last.Size.X + width, MathF.Max(last.Size.Y, height));
                runs[^1] = last with { TextLength = last.TextLength + length, Size = mergedSize };
                cursor.X += width;
                cursor.LineHeight = MathF.Max(cursor.LineHeight, height);
                cursor.HasLineContent = true;
                return;
            }
        }

        runs.Add(new(segmentIndex, start, length, (cursor.X, 0f), (width, height), false));
        cursor.X += width;
        cursor.LineHeight = MathF.Max(cursor.LineHeight, height);
        cursor.HasLineContent = true;
    }

    private void FlushLine(in LayoutContext ctx, ref LineCursor cursor)
    {
        var alignWidth = ctx.MaxWidth > 0f ? ctx.MaxWidth : cursor.X;
        var shiftX = alignment switch
        {
            TextLineAlignment.Center => MathF.Max(0f, (alignWidth - cursor.X) * 0.5f),
            TextLineAlignment.Right => MathF.Max(0f, alignWidth - cursor.X),
            _ => 0f,
        };

        for (var i = cursor.RunStart; i < runs.Count; i++)
        {
            var run = runs[i];
            var finalOffset = new Vec2(run.Offset.X + shiftX, cursor.Y + ((cursor.LineHeight - run.Size.Y) * 0.5f));
            runs[i] = run with { Offset = finalOffset };
            var linkKey = ctx.Segments[run.SegmentIndex].LinkKey;

            if (linkKey != null)
                hitboxes.Add(new(new(finalOffset, finalOffset + run.Size), linkKey));
        }

        cursor.Y += cursor.LineHeight;
        cursor.X = 0f;
        cursor.LineHeight = ctx.DefaultLineHeight;
        cursor.RunStart = runs.Count;
        cursor.HasLineContent = false;
    }

    private static int NextTokenEnd(ReadOnlySpan<char> text, int start)
    {
        var i = start;

        while (i < text.Length && text[i] == ' ')
            i++;

        while (i < text.Length && text[i] != ' ' && text[i] != '\n' && text[i] != '\r')
            i++;

        return i;
    }

    private readonly record struct LinkHitbox(Box2 Bounds, string LinkKey);
    private readonly record struct CacheKey(bool Valid, int Revision, float Width, float Scale, float ContentHeight);
    private readonly record struct LayoutContext(
        SpriteBatchWriter Sprites, UiRichTextSegment[] Segments, float MaxWidth, float Scale, float DefaultLineHeight);

    private struct LineCursor
    {
        public float X;
        public float Y;
        public float LineHeight;
        public int RunStart;
        public bool HasLineContent;
    }
}
