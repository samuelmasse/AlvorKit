namespace AlvorKit;

/// <summary>Generates grid contact sheets and JSON tile manifests from decoded video streams.</summary>
internal static class VideoSheetGenerator
{
    private static readonly JsonSerializerOptions ManifestJson = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    /// <summary>Samples frames over a time range and writes PNG contact sheets plus <c>manifest.json</c>.</summary>
    internal static VideoSheetResult Generate(
        string mediaPath,
        string outputDir,
        double startSeconds,
        double? endSeconds,
        double stepSeconds,
        int cols,
        int rows,
        int thumbWidth)
    {
        if (stepSeconds <= 0 || cols <= 0 || rows <= 0 || thumbWidth <= 0)
            throw new ArgumentOutOfRangeException(nameof(stepSeconds), "Sheet step, grid dimensions, and width must be positive.");

        var fullDir = Path.GetFullPath(outputDir);
        Directory.CreateDirectory(fullDir);
        var markers = VideoTimelineReader.ReadForMedia(mediaPath);

        using var decoder = VideoFrameExtractor.OpenDecoder(mediaPath);
        var info = decoder.Info;

        if (!info.HasVideo)
            throw new InvalidDataException("Media file has no video stream.");

        var thumbHeight = Math.Max(1, (int)Math.Round((double)thumbWidth * info.Size.Y / info.Size.X));
        var thumbSize = new Vec2i(thumbWidth, thumbHeight);
        var rgba = new byte[info.RgbaByteCount];
        var nextPts = Math.Max(0.0, startSeconds);
        var maxPts = endSeconds ?? double.PositiveInfinity;
        var frames = new List<(long Index, double Pts, byte[] Thumb)>();
        var currentIndex = 0L;

        while (true)
        {
            var read = decoder.ReadNext(rgba, []);

            if (read.IsEndOfStream)
                break;

            if (!read.IsVideo)
                continue;

            var pts = read.Timestamp.TotalSeconds;

            if (pts > maxPts)
                break;

            if (pts + 1e-4 >= nextPts)
            {
                frames.Add((currentIndex, pts, RgbaPngWriter.Downscale(rgba, info.Size, thumbSize)));
                nextPts = pts + stepSeconds;
            }

            currentIndex++;
        }

        var perSheet = cols * rows;
        var sheetPaths = new List<string>();
        var tiles = new List<VideoSheetTile>(frames.Count);
        var sheetSize = new Vec2i(cols * thumbWidth, rows * thumbHeight);

        for (var offset = 0; offset < frames.Count; offset += perSheet)
        {
            var sheetIndex = sheetPaths.Count;
            var count = Math.Min(perSheet, frames.Count - offset);
            var canvas = new byte[sheetSize.X * sheetSize.Y * 4];

            for (var i = 0; i < count; i++)
            {
                var entry = frames[offset + i];
                BlitTile(canvas, sheetSize.X, entry.Thumb, thumbSize, (i % cols) * thumbWidth, (i / cols) * thumbHeight);
                tiles.Add(new(sheetIndex, i, entry.Index, entry.Pts, VideoFrameExtractor.NearestMarker(markers, entry.Pts)));
            }

            var t0 = frames[offset].Pts;
            var t1 = frames[offset + count - 1].Pts;
            var sheetPath = Path.Combine(fullDir, string.Format(
                CultureInfo.InvariantCulture, "sheet_{0:D2}_{1:0000}s_to_{2:0000}s.png", sheetIndex, t0, t1));
            RgbaPngWriter.WriteFile(sheetPath, sheetSize, canvas);
            sheetPaths.Add(sheetPath);
        }

        var manifestPath = Path.Combine(fullDir, "manifest.json");
        File.WriteAllText(manifestPath, JsonSerializer.Serialize(tiles, ManifestJson));
        return new(Path.GetFullPath(mediaPath), fullDir, manifestPath, sheetPaths.Count, tiles.Count, [.. sheetPaths]);
    }

    private static void BlitTile(byte[] canvas, int canvasWidth, byte[] tile, Vec2i tileSize, int offsetX, int offsetY)
    {
        var tileRow = tileSize.X * 4;

        for (var y = 0; y < tileSize.Y; y++)
            tile.AsSpan(y * tileRow, tileRow).CopyTo(canvas.AsSpan((((offsetY + y) * canvasWidth) + offsetX) * 4));
    }
}
