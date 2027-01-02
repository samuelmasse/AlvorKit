namespace AlvorKit;

/// <summary>Lossless PNG encoder for AlvorBridge framebuffer snapshots from RGBA pixels or 24-bit BMP images.</summary>
public static class BridgePngEncoder
{
    /// <summary>Encodes top-down RGBA8 pixels into a PNG image scaled to at most <paramref name="maxWidth"/> pixels wide.</summary>
    public static BridgeCapturedImage EncodeRgba(ReadOnlySpan<byte> rgba, int width, int height, int maxWidth)
    {
        if (width <= 0 || height <= 0 || rgba.Length < width * height * 4)
            throw new ArgumentException("Invalid RGBA framebuffer dimensions or length.", nameof(rgba));

        var dstWidth = maxWidth > 0 && width > maxWidth ? maxWidth : width;
        var dstHeight = dstWidth == width ? height : Math.Max(1, (int)Math.Round(height * (dstWidth / (double)width)));
        var png = PngBuilder.Create(dstWidth, dstHeight, true);

        for (var y = 0; y < dstHeight; y++)
        {
            var sy = dstHeight == height ? y : (int)((long)y * height / dstHeight);
            var srcRow = sy * width * 4;

            for (var x = 0; x < dstWidth; x++)
            {
                var sx = dstWidth == width ? x : (int)((long)x * width / dstWidth);
                var idx = srcRow + sx * 4;
                png.SetPixel(new Pixel(rgba[idx], rgba[idx + 1], rgba[idx + 2], rgba[idx + 3], false), x, y);
            }
        }

        using var stream = new MemoryStream();
        png.Save(stream);
        return new("image/png", stream.ToArray());
    }

    /// <summary>Converts an uncompressed 24-bit top-down or bottom-up BMP image into a lossless RGB PNG image.</summary>
    public static BridgeCapturedImage FromBmp(ReadOnlySpan<byte> bmp)
    {
        if (bmp.Length < BridgeBmpEncoder.HeaderSize || bmp[0] != (byte)'B' || bmp[1] != (byte)'M')
            throw new ArgumentException("Input is not a valid BMP image.", nameof(bmp));

        var pixelOffset = BinaryPrimitives.ReadInt32LittleEndian(bmp[10..14]);
        var width = BinaryPrimitives.ReadInt32LittleEndian(bmp[18..22]);
        var signedHeight = BinaryPrimitives.ReadInt32LittleEndian(bmp[22..26]);
        var bitsPerPixel = BinaryPrimitives.ReadInt16LittleEndian(bmp[28..30]);
        var bottomUp = signedHeight > 0;
        var height = Math.Abs(signedHeight);

        if (width <= 0 || height <= 0 || bitsPerPixel != 24 || pixelOffset < BridgeBmpEncoder.HeaderSize)
            throw new ArgumentException("Only uncompressed 24-bit BMP images can be converted to PNG.", nameof(bmp));

        var stride = (width * 3 + 3) & ~3;

        if ((long)pixelOffset + (long)stride * height > bmp.Length)
            throw new ArgumentException("Truncated BMP pixel payload.", nameof(bmp));

        var png = PngBuilder.Create(width, height, false);

        for (var y = 0; y < height; y++)
        {
            var srcY = bottomUp ? height - 1 - y : y;
            var rowStart = pixelOffset + srcY * stride;

            for (var x = 0; x < width; x++)
            {
                var idx = rowStart + x * 3;
                png.SetPixel(new Pixel(bmp[idx + 2], bmp[idx + 1], bmp[idx], 255, false), x, y);
            }
        }

        using var stream = new MemoryStream();
        png.Save(stream);
        return new("image/png", stream.ToArray());
    }
}
