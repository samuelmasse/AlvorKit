namespace AlvorKit;

/// <summary>Resamples square RGBA8 icon images using premultiplied-alpha filtering.</summary>
internal static class IconResampler
{
    /// <summary>Standard multi-DPI Windows and GLFW icon frame sizes in ascending order.</summary>
    internal static ReadOnlySpan<int> StandardSizes => [16, 24, 32, 48, 64, 128, 256];

    /// <summary>Resizes a square RGBA8 image to <paramref name="targetSize"/> by <paramref name="targetSize"/>.</summary>
    internal static IconImage Resize(IconImage source, int targetSize)
    {
        if (source.Width != source.Height)
            throw new InvalidOperationException($"Icon image must be square, but was {source.Width}x{source.Height}.");

        if (source.Width < 16)
            throw new InvalidOperationException($"Icon image must be at least 16x16, but was {source.Width}x{source.Height}.");

        if (targetSize <= 0 || targetSize > 256)
            throw new ArgumentOutOfRangeException(nameof(targetSize), "Target icon size must be between 1 and 256.");

        if (source.Width == targetSize)
            return new(targetSize, targetSize, [.. source.Rgba]);

        if (targetSize > source.Width && targetSize % source.Width == 0)
            return UpscaleExact(source, targetSize);

        return ResampleBoxArea(source, targetSize);
    }

    /// <summary>Replicates pixels cleanly for exact integer upscaling of pixel-art icons.</summary>
    private static IconImage UpscaleExact(IconImage source, int targetSize)
    {
        var scale = targetSize / source.Width;
        var output = new byte[targetSize * targetSize * 4];
        var src = source.Rgba;

        for (var y = 0; y < targetSize; y++)
        {
            var sy = y / scale;

            for (var x = 0; x < targetSize; x++)
            {
                var sx = x / scale;
                var srcOffset = (sy * source.Width + sx) * 4;
                var dstOffset = (y * targetSize + x) * 4;
                output[dstOffset] = src[srcOffset];
                output[dstOffset + 1] = src[srcOffset + 1];
                output[dstOffset + 2] = src[srcOffset + 2];
                output[dstOffset + 3] = src[srcOffset + 3];
            }
        }

        return new(targetSize, targetSize, output);
    }

    /// <summary>Resamples using exact premultiplied-alpha box/area coverage to avoid dark fringes.</summary>
    private static IconImage ResampleBoxArea(IconImage source, int targetSize)
    {
        var srcSize = source.Width;
        var src = source.Rgba;
        var output = new byte[targetSize * targetSize * 4];
        var ratio = (double)srcSize / targetSize;

        for (var y = 0; y < targetSize; y++)
        {
            var y0 = y * ratio;
            var y1 = (y + 1) * ratio;
            var syStart = Math.Max(0, (int)Math.Floor(y0));
            var syEnd = Math.Min(srcSize - 1, (int)Math.Ceiling(y1) - 1);

            for (var x = 0; x < targetSize; x++)
            {
                var x0 = x * ratio;
                var x1 = (x + 1) * ratio;
                var sxStart = Math.Max(0, (int)Math.Floor(x0));
                var sxEnd = Math.Min(srcSize - 1, (int)Math.Ceiling(x1) - 1);
                SampleRegion(src, srcSize, x0, x1, y0, y1, sxStart, sxEnd, syStart, syEnd, output, (y * targetSize + x) * 4);
            }
        }

        return new(targetSize, targetSize, output);
    }

    /// <summary>Integrates premultiplied RGBA coverage across the overlapping source pixel footprint.</summary>
    private static void SampleRegion(
        byte[] src,
        int srcSize,
        double x0,
        double x1,
        double y0,
        double y1,
        int sxStart,
        int sxEnd,
        int syStart,
        int syEnd,
        byte[] dst,
        int dstOffset)
    {
        double sumR = 0;
        double sumG = 0;
        double sumB = 0;
        double sumA = 0;
        double totalWeight = 0;

        for (var sy = syStart; sy <= syEnd; sy++)
        {
            var wy = Math.Min(sy + 1.0, y1) - Math.Max(sy, y0);

            if (wy <= 0)
                continue;

            var rowOffset = sy * srcSize;

            for (var sx = sxStart; sx <= sxEnd; sx++)
            {
                var wx = Math.Min(sx + 1.0, x1) - Math.Max(sx, x0);

                if (wx <= 0)
                    continue;

                var weight = wx * wy;
                var srcOffset = (rowOffset + sx) * 4;
                var alpha = src[srcOffset + 3] / 255.0;
                var colorWeight = weight * alpha;
                sumR += src[srcOffset] * colorWeight;
                sumG += src[srcOffset + 1] * colorWeight;
                sumB += src[srcOffset + 2] * colorWeight;
                sumA += src[srcOffset + 3] * weight;
                totalWeight += weight;
            }
        }

        if (totalWeight <= 0)
            return;

        var avgA = sumA / totalWeight;
        var outA = ClampByte(avgA);
        dst[dstOffset + 3] = outA;

        if (outA == 0)
            return;

        var alphaScale = sumA / 255.0;
        dst[dstOffset] = ClampByte(sumR / alphaScale);
        dst[dstOffset + 1] = ClampByte(sumG / alphaScale);
        dst[dstOffset + 2] = ClampByte(sumB / alphaScale);
    }

    /// <summary>Rounds and clamps a floating-point channel value to an 8-bit unsigned byte.</summary>
    private static byte ClampByte(double value) => (byte)Math.Clamp((int)Math.Round(value), 0, 255);
}
