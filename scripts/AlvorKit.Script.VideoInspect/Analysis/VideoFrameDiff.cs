namespace AlvorKit;

/// <summary>Computes exact pixel-by-pixel differences and amplified heatmaps across two media files.</summary>
internal static class VideoFrameDiff
{
    /// <summary>Compares one frame across <paramref name="mediaA"/> and <paramref name="mediaB"/> pixel-by-pixel.</summary>
    internal static VideoDiffResult Compare(
        string mediaA,
        string mediaB,
        long? frameIndex,
        double? timeSeconds,
        string? heatmapPath)
    {
        var (sizeA, rgbaA, actualA, _) = VideoFrameExtractor.DecodeSingleFrame(mediaA, frameIndex, timeSeconds);
        var (sizeB, rgbaB, _, _) = VideoFrameExtractor.DecodeSingleFrame(mediaB, frameIndex, timeSeconds);

        if (sizeA != sizeB)
            throw new InvalidDataException($"Frame size mismatch: {sizeA.X}x{sizeA.Y} vs {sizeB.X}x{sizeB.Y}.");

        var pixelCount = (long)sizeA.X * sizeA.Y;
        var changed = 0L;
        var maxDelta = 0;
        var absSum = 0L;
        var sqSum = 0.0;
        var heatmap = !string.IsNullOrWhiteSpace(heatmapPath) ? new byte[rgbaA.Length] : null;

        for (var p = 0; p < pixelCount; p++)
        {
            var i = p * 4;
            var dr = Math.Abs(rgbaA[i] - rgbaB[i]);
            var dg = Math.Abs(rgbaA[i + 1] - rgbaB[i + 1]);
            var db = Math.Abs(rgbaA[i + 2] - rgbaB[i + 2]);
            var localMax = Math.Max(dr, Math.Max(dg, db));

            if (localMax > 0)
                changed++;

            if (localMax > maxDelta)
                maxDelta = localMax;

            absSum += dr + dg + db;
            sqSum += (dr * dr) + (dg * dg) + (db * db);

            if (heatmap != null)
            {
                heatmap[i] = (byte)Math.Min(255, localMax * 8);
                heatmap[i + 1] = (byte)Math.Min(255, dg * 4);
                heatmap[i + 2] = (byte)Math.Min(255, db * 4);
                heatmap[i + 3] = 255;
            }
        }

        var mae = absSum / (double)(pixelCount * 3);
        var mse = sqSum / (pixelCount * 3);
        var psnr = mse <= 0.0 ? double.PositiveInfinity : 10.0 * Math.Log10((255.0 * 255.0) / mse);
        string? fullHeatmap = null;

        if (heatmap != null)
        {
            fullHeatmap = Path.GetFullPath(heatmapPath!);
            RgbaPngWriter.WriteFile(fullHeatmap, sizeA, heatmap);
        }

        return new(
            Path.GetFullPath(mediaA),
            Path.GetFullPath(mediaB),
            actualA,
            sizeA.X,
            sizeA.Y,
            changed == 0,
            changed,
            maxDelta,
            mae,
            double.IsPositiveInfinity(psnr) ? 999.0 : Math.Round(psnr, 2),
            fullHeatmap);
    }
}
