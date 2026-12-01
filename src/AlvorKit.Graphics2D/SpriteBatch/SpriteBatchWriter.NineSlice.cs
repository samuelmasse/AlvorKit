namespace AlvorKit;

public partial class SpriteBatchWriter
{
    /// <summary>Draws a single texture using 9-slice insets (left, top, right, bottom) in texture pixels.</summary>
    public void DrawNineSlice(Texture texture, Vec2 position, Vec2 size, Vec4 insets, Vec4 color) =>
        DrawNineSlice(texture, position, size, Vec2.Zero, texture.Size, insets, insets, color);

    /// <summary>Draws a texture subregion using 9-slice insets (left, top, right, bottom) in texture pixels.</summary>
    public void DrawNineSlice(
        Texture texture,
        Vec2 position,
        Vec2 size,
        Vec2 subPosition,
        Vec2 subSize,
        Vec4 insets,
        Vec4 color) =>
        DrawNineSlice(texture, position, size, subPosition, subSize, insets, insets, color);

    /// <summary>Draws a texture subregion using 9-slice source pixel insets and explicit destination border sizes.</summary>
    public void DrawNineSlice(
        Texture texture,
        Vec2 position,
        Vec2 size,
        Vec2 subPosition,
        Vec2 subSize,
        Vec4 insets,
        Vec4 borderSizes,
        Vec4 color)
    {
        if (size.X <= 0f || size.Y <= 0f || subSize.X <= 0f || subSize.Y <= 0f)
            return;

        var srcLeft = Math.Clamp(insets.X, 0f, subSize.X);
        var srcTop = Math.Clamp(insets.Y, 0f, subSize.Y);
        var srcRight = Math.Clamp(insets.Z, 0f, subSize.X - srcLeft);
        var srcBottom = Math.Clamp(insets.W, 0f, subSize.Y - srcTop);

        var dstLeft = Math.Max(0f, borderSizes.X);
        var dstTop = Math.Max(0f, borderSizes.Y);
        var dstRight = Math.Max(0f, borderSizes.Z);
        var dstBottom = Math.Max(0f, borderSizes.W);

        var horizontalSum = dstLeft + dstRight;

        if (horizontalSum > size.X && horizontalSum > 0f)
        {
            var scaleX = size.X / horizontalSum;
            dstLeft *= scaleX;
            dstRight *= scaleX;
        }

        var verticalSum = dstTop + dstBottom;

        if (verticalSum > size.Y && verticalSum > 0f)
        {
            var scaleY = size.Y / verticalSum;
            dstTop *= scaleY;
            dstBottom *= scaleY;
        }

        Span<float> dstX = [position.X, position.X + dstLeft, position.X + size.X - dstRight, position.X + size.X];
        Span<float> dstY = [position.Y, position.Y + dstTop, position.Y + size.Y - dstBottom, position.Y + size.Y];
        Span<float> srcX = [subPosition.X, subPosition.X + srcLeft, subPosition.X + subSize.X - srcRight, subPosition.X + subSize.X];
        Span<float> srcY = [subPosition.Y, subPosition.Y + srcTop, subPosition.Y + subSize.Y - srcBottom, subPosition.Y + subSize.Y];

        for (var row = 0; row < 3; row++)
        {
            var dstH = dstY[row + 1] - dstY[row];
            var srcH = srcY[row + 1] - srcY[row];

            if (dstH <= 0f || srcH <= 0f)
                continue;

            for (var col = 0; col < 3; col++)
            {
                var dstW = dstX[col + 1] - dstX[col];
                var srcW = srcX[col + 1] - srcX[col];

                if (dstW <= 0f || srcW <= 0f)
                    continue;

                Draw(texture, (dstX[col], dstY[row]), (dstW, dstH), (srcX[col], srcY[row]), (srcW, srcH), color);
            }
        }
    }
}
