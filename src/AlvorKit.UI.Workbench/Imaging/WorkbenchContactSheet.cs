namespace AlvorKit;

/// <summary>Stitches captured workbench story tiles into a labeled dark-grid PNG contact sheet using pure managed RGBA.</summary>
public static class WorkbenchContactSheet
{
    private const int OuterPadding = 16;
    private const int TileGap = 16;
    private const int HeaderHeight = 32;
    private const int BorderThickness = 2;
    private const int DefaultMaxTileWidth = 640;

    private static readonly Vec4u8 CanvasBackground = new(18, 20, 24, 255);
    private static readonly Vec4u8 CardBackground = new(26, 29, 36, 255);
    private static readonly Vec4u8 HeaderBackground = new(34, 38, 48, 255);
    private static readonly Vec4u8 PassBorder = new(60, 68, 84, 255);
    private static readonly Vec4u8 FailBorder = new(220, 56, 56, 255);
    private static readonly Vec4u8 PassBadge = new(30, 126, 69, 255);
    private static readonly Vec4u8 WarnBadge = new(184, 134, 11, 255);
    private static readonly Vec4u8 FailBadge = new(198, 40, 40, 255);
    private static readonly Vec4u8 TitleColor = new(236, 240, 246, 255);
    private static readonly Vec4u8 BadgeTextColor = new(255, 255, 255, 255);

    /// <summary>Composes <paramref name="tiles"/> into a PNG byte array with automatic column layout.</summary>
    public static byte[] ComposePng(ReadOnlySpan<WorkbenchTileCapture> tiles)
    {
        var columns = tiles.IsEmpty ? 1 : Math.Clamp((int)Math.Ceiling(Math.Sqrt(tiles.Length)), 1, 4);
        return ComposePng(tiles, columns, DefaultMaxTileWidth);
    }

    /// <summary>Composes <paramref name="tiles"/> into a PNG byte array with explicit <paramref name="columns"/> and tile width.</summary>
    public static byte[] ComposePng(ReadOnlySpan<WorkbenchTileCapture> tiles, int columns, int maxTileWidth)
    {
        if (tiles.IsEmpty)
            throw new ArgumentException("At least one tile is required to compose a contact sheet.", nameof(tiles));

        ArgumentOutOfRangeException.ThrowIfLessThan(columns, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxTileWidth, 64);

        var cols = Math.Min(columns, tiles.Length);
        var rows = (tiles.Length + cols - 1) / cols;
        ComputeCellSize(tiles, maxTileWidth, out var contentW, out var contentH);

        var tileW = contentW + BorderThickness * 2;
        var tileH = HeaderHeight + contentH + BorderThickness * 2;
        var totalW = OuterPadding * 2 + cols * tileW + (cols - 1) * TileGap;
        var totalH = OuterPadding * 2 + rows * tileH + (rows - 1) * TileGap;
        var canvas = new byte[totalW * totalH * 4];
        FillRect(canvas, totalW, totalH, 0, 0, totalW, totalH, CanvasBackground);

        for (var i = 0; i < tiles.Length; i++)
        {
            var tile = tiles[i];
            var col = i % cols;
            var row = i / cols;
            var tileX = OuterPadding + col * (tileW + TileGap);
            var tileY = OuterPadding + row * (tileH + TileGap);
            DrawTile(canvas, totalW, totalH, tileX, tileY, tileW, tileH, contentW, contentH, tile);
        }

        return BridgePngEncoder.EncodeRgba(canvas, totalW, totalH, 0).Bytes;
    }

    private static void ComputeCellSize(
        ReadOnlySpan<WorkbenchTileCapture> tiles,
        int maxTileWidth,
        out int contentW,
        out int contentH)
    {
        var maxW = 0;
        var maxH = 0;

        for (var i = 0; i < tiles.Length; i++)
        {
            var tile = tiles[i];

            if (tile.Width <= 0 || tile.Height <= 0 || tile.Rgba.Length < tile.Width * tile.Height * 4)
                throw new ArgumentException($"Tile '{tile.StoryId}' has invalid RGBA dimensions or buffer length.", nameof(tiles));

            var scaledW = Math.Min(tile.Width, maxTileWidth);
            var scaledH = scaledW == tile.Width
                ? tile.Height
                : Math.Max(1, (int)Math.Round(tile.Height * (scaledW / (double)tile.Width)));
            maxW = Math.Max(maxW, scaledW);
            maxH = Math.Max(maxH, scaledH);
        }

        contentW = Math.Max(160, maxW);
        contentH = Math.Max(90, maxH);
    }

    private static void DrawTile(
        Span<byte> canvas,
        int canvasW,
        int canvasH,
        int x,
        int y,
        int tileW,
        int tileH,
        int contentW,
        int contentH,
        WorkbenchTileCapture tile)
    {
        var borderColor = tile.ErrorCount > 0 ? FailBorder : PassBorder;
        FillRect(canvas, canvasW, canvasH, x, y, tileW, tileH, borderColor);

        var innerX = x + BorderThickness;
        var innerY = y + BorderThickness;
        FillRect(canvas, canvasW, canvasH, innerX, innerY, contentW, HeaderHeight, HeaderBackground);
        FillRect(canvas, canvasW, canvasH, innerX, innerY + HeaderHeight, contentW, contentH, CardBackground);

        DrawHeader(canvas, canvasW, canvasH, innerX, innerY, contentW, tile);
        BlitFit(canvas, canvasW, canvasH, innerX, innerY + HeaderHeight, contentW, contentH, tile);
    }

    private static void DrawHeader(
        Span<byte> canvas,
        int canvasW,
        int canvasH,
        int x,
        int y,
        int width,
        WorkbenchTileCapture tile)
    {
        var (badgeText, badgeColor) = tile.ErrorCount > 0
            ? ($"FAIL ({tile.ErrorCount})", FailBadge)
            : tile.WarningCount > 0
                ? ($"WARN ({tile.WarningCount})", WarnBadge)
                : ("PASS", PassBadge);

        var badgeTextW = WorkbenchBitmapFont.MeasureWidth(badgeText, 1);
        var badgeW = badgeTextW + 14;
        var badgeH = 18;
        var badgeX = x + width - badgeW - 8;
        var badgeY = y + (HeaderHeight - badgeH) / 2;
        FillRect(canvas, canvasW, canvasH, badgeX, badgeY, badgeW, badgeH, badgeColor);
        WorkbenchBitmapFont.DrawText(
            canvas, canvasW, canvasH, badgeX + 7, badgeY + (badgeH - WorkbenchBitmapFont.GlyphHeight) / 2,
            badgeText, BadgeTextColor, 1);

        var label = $"{tile.StoryId} | {tile.ViewportSpec}";
        var maxTitlePx = Math.Max(0, badgeX - (x + 10) - 8);
        var maxChars = maxTitlePx / WorkbenchBitmapFont.GlyphAdvance;

        if (label.Length > maxChars && maxChars > 3)
            label = label[..(maxChars - 3)] + "...";

        var textY = y + (HeaderHeight - WorkbenchBitmapFont.GlyphHeight) / 2;
        WorkbenchBitmapFont.DrawText(canvas, canvasW, canvasH, x + 10, textY, label, TitleColor, 1);
    }

    private static void BlitFit(
        Span<byte> canvas,
        int canvasW,
        int canvasH,
        int dstX,
        int dstY,
        int boxW,
        int boxH,
        WorkbenchTileCapture tile)
    {
        var scale = Math.Min(boxW / (double)tile.Width, boxH / (double)tile.Height);
        var drawW = Math.Max(1, (int)Math.Round(tile.Width * scale));
        var drawH = Math.Max(1, (int)Math.Round(tile.Height * scale));
        var offsetX = dstX + (boxW - drawW) / 2;
        var offsetY = dstY + (boxH - drawH) / 2;
        var src = tile.Rgba.AsSpan();

        for (var y = 0; y < drawH; y++)
        {
            var py = offsetY + y;

            if ((uint)py >= (uint)canvasH)
                continue;

            var sy = (int)((long)y * tile.Height / drawH);
            var srcRow = sy * tile.Width * 4;
            var dstRow = py * canvasW * 4;

            for (var x = 0; x < drawW; x++)
            {
                var px = offsetX + x;

                if ((uint)px >= (uint)canvasW)
                    continue;

                var sx = (int)((long)x * tile.Width / drawW);
                var sIdx = srcRow + sx * 4;
                var dIdx = dstRow + px * 4;
                canvas[dIdx] = src[sIdx];
                canvas[dIdx + 1] = src[sIdx + 1];
                canvas[dIdx + 2] = src[sIdx + 2];
                canvas[dIdx + 3] = 255;
            }
        }
    }

    private static void FillRect(
        Span<byte> canvas,
        int canvasW,
        int canvasH,
        int x,
        int y,
        int w,
        int h,
        Vec4u8 color)
    {
        var x0 = Math.Max(0, x);
        var y0 = Math.Max(0, y);
        var x1 = Math.Min(canvasW, x + w);
        var y1 = Math.Min(canvasH, y + h);

        for (var py = y0; py < y1; py++)
        {
            var rowStart = py * canvasW * 4;

            for (var px = x0; px < x1; px++)
            {
                var idx = rowStart + px * 4;
                canvas[idx] = color.X;
                canvas[idx + 1] = color.Y;
                canvas[idx + 2] = color.Z;
                canvas[idx + 3] = color.W;
            }
        }
    }
}
