namespace AlvorKit;

internal class UiDraw(SpriteBatchWriter sprites, UiScale scale, UiPosition position, UiClipping clipping)
{
    internal void Draw(Ent n)
    {
        var clip = sprites.Clip;
        sprites.Clip = clipping.IntersectClips(clip, new(n.PositionR, n.PositionR + n.SizeR));

        DrawNode(n);
        foreach (var sc in n.NodesR.Span)
        {
            if (sc.IsFloatingFV.Resolve())
                continue;

            Draw(sc);
        }

        foreach (var sc in n.NodesR.Span)
        {
            if (!sc.IsFloatingFV.Resolve())
                continue;

            Draw(sc);
        }

        sprites.Clip = clip;
    }

    private void DrawNode(Ent n)
    {
        DrawFlatSurface(n);
        DrawTexture(n);
        DrawText(n);

        n.OnDrawFV.Resolve()?.Invoke();
        n.OnFrameFV.Resolve()?.Invoke();
    }

    private void DrawFlatSurface(Ent n)
    {
        var color = n.ColorFV.Resolve();
        if (n.SizeR == (0, 0) || color.W == 0)
            return;

        sprites.Draw(n.PositionR, n.SizeR, color);
    }

    private void DrawTexture(Ent n)
    {
        var texture = n.TextureFV.Resolve();
        if (texture == null)
            return;

        var color = n.TextureColorFV.Resolve() ?? Vec4.One;
        var margin = n.TextureMarginFV.Resolve();
        var position = n.PositionR + margin.Xy;
        var size = n.SizeR - margin.Xy - margin.Zw;
        var subSizeRelative = n.TextureSubSizeRelativeFV.Resolve();
        var subSizeFixed = n.TextureSubSizeFV.Resolve();
        var subSize = subSizeRelative.HasValue || subSizeFixed.HasValue
            ? (subSizeRelative ?? default) * size + (subSizeFixed ?? default)
            : texture.Size;
        var anchor = n.TextureOriginRelativeFV.Resolve();
        var subPosition = (n.TextureSubPositionFV.Resolve() ?? Vec2.Zero)
            - (anchor ?? default) * subSize;
        var textureSnap = n.TextureAlignmentSnapFV.Resolve();
        subPosition = (Snap.Round(subPosition.X, textureSnap), Snap.Round(subPosition.Y, textureSnap));
        var rotation = n.TextureRotationFV.Resolve() ?? SpriteBatchRotation.None;
        var flip = n.TextureFlipFV.Resolve() ?? SpriteBatchFlip.None;
        var nineSlice = n.TextureNineSliceFV.Resolve();

        if (nineSlice.HasValue)
        {
            var border = n.TextureNineSliceBorderFV.Resolve() ?? nineSlice.Value;
            sprites.DrawNineSlice(texture, position, size, subPosition, subSize, nineSlice.Value, border, color);
            return;
        }

        sprites.Draw(texture, position, size, subPosition, subSize, color, rotation, flip);
    }

    private void DrawText(Ent n)
    {
        var font = n.FontFV.Resolve();
        if (font == null)
            return;

        var fontSize = (int)(n.FontSizeFV.Resolve() * scale.Scale);
        if (fontSize <= 0)
            return;

        var text = n.TextFV.Resolve();
        if (text.IsEmpty)
            return;

        var textColor = n.TextColorFV.Resolve();
        if (textColor.W == 0)
            return;

        var alignment = n.TextAlignmentFV.Resolve() ?? Alignment.Center;
        var glyphSnap = n.TextGlyphAlignmentSnapFV.Resolve() * scale.Scale;
        var fontPadding = n.FontPaddingFV.Resolve();
        var textPadding = n.TextPaddingFV.Resolve();
        var contentOffset = fontPadding.Xy + textPadding.Xy;
        var contentSize = n.SizeR - contentOffset - fontPadding.Zw - textPadding.Zw;
        var wrap = n.TextWrapFV.Resolve();
        var multiLine = wrap || text.IndexOf('\n') >= 0;
        var sizedFont = font.Size(fontSize);
        var maxWidthPx = wrap ? Math.Max(0f, contentSize.X * scale.Scale) : 0f;
        var size = multiLine
            ? sprites.MeasureWrapped(sizedFont, text, maxWidthPx, glyphSnap) / scale.Scale
            : new Vec2(
                sprites.Measure(sizedFont, text, glyphSnap) / scale.Scale,
                sizedFont.Metrics.Height / scale.Scale);

        var alignSize = wrap ? new Vec2(contentSize.X, size.Y) : size;
        var offset = position.Align(contentOffset, alignSize, contentSize, alignment, 0);

        if (!multiLine)
            offset.Y += size.Y / 2;

        offset += n.TextOffsetFV.Resolve();

        var blockSnap = n.TextAlignmentSnapFV.Resolve();
        offset.X = Snap.Round(offset.X, blockSnap);
        offset.Y = Snap.Round(offset.Y, blockSnap);

        var pos = n.PositionR + offset;
        var lineAlign = (alignment & Alignment.Right) != 0
            ? TextLineAlignment.Right
            : (alignment & Alignment.Horizontal) != 0 ? TextLineAlignment.Center : TextLineAlignment.Left;
        var drawWidthPx = wrap ? maxWidthPx : 0f;

        var shadowOffset = n.TextShadowOffsetFV.Resolve();

        if (shadowOffset.HasValue)
        {
            var shadowColor = n.TextShadowColorFV.Resolve()
                ?? (n.TextShadowColorRelativeFV.Resolve() is { } relative
                    ? relative * textColor
                    : new Vec4(0f, 0f, 0f, textColor.W * 0.75f));
            var shadowPos = (pos + shadowOffset.Value) * scale.Scale;

            if (multiLine)
                sprites.WriteWrapped(sizedFont, text, shadowPos, drawWidthPx, lineAlign, shadowColor, scale.Scale, glyphSnap);
            else sprites.Write(sizedFont, text, shadowPos, shadowColor, scale.Scale, glyphSnap);
        }

        if (multiLine)
            sprites.WriteWrapped(sizedFont, text, pos * scale.Scale, drawWidthPx, lineAlign, textColor, scale.Scale, glyphSnap);
        else sprites.Write(sizedFont, text, pos * scale.Scale, textColor, scale.Scale, glyphSnap);
    }
}
