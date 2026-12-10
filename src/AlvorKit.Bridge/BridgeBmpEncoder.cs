namespace AlvorKit;

/// <summary>Fast zero-compression 24-bit BMP encoder for downsampled loopback AlvorBridge POV backdrops.</summary>
public static class BridgeBmpEncoder
{
    /// <summary>Size in bytes of the standard 24-bit BMP file + DIB header.</summary>
    public const int HeaderSize = 54;

    /// <summary>Writes a 24-bit bottom-up BMP header in place ahead of 4-byte-aligned BGR24 scanlines.</summary>
    public static BridgeCapturedImage WrapBottomUpBgr24(byte[] buffer, int width, int height)
    {
        var stride = (width * 3 + 3) & ~3;
        var pixelBytes = stride * height;

        if (width <= 0 || height <= 0 || buffer.Length < HeaderSize + pixelBytes)
            throw new ArgumentException("Invalid BGR24 buffer dimensions or length.", nameof(buffer));

        WriteHeader(buffer.AsSpan(0, HeaderSize), width, height, pixelBytes, buffer.Length);
        return new("image/bmp", buffer);
    }

    /// <summary>Encodes top-down RGBA8 pixels into a 24-bit BMP image scaled to at most <paramref name="maxWidth"/> pixels wide.</summary>
    public static BridgeCapturedImage EncodeRgba(ReadOnlySpan<byte> rgba, int width, int height, int maxWidth)
    {
        if (width <= 0 || height <= 0 || rgba.Length < width * height * 4)
            throw new ArgumentException("Invalid RGBA framebuffer dimensions or length.", nameof(rgba));

        var dstWidth = maxWidth > 0 && width > maxWidth ? maxWidth : width;
        var dstHeight = dstWidth == width ? height : Math.Max(1, (int)Math.Round(height * (dstWidth / (double)width)));
        var stride = (dstWidth * 3 + 3) & ~3;
        var pixelBytes = stride * dstHeight;
        var bytes = new byte[HeaderSize + pixelBytes];

        WriteHeader(bytes.AsSpan(0, HeaderSize), dstWidth, -dstHeight, pixelBytes, bytes.Length);

        for (var y = 0; y < dstHeight; y++)
        {
            var sy = dstHeight == height ? y : (int)((long)y * height / dstHeight);
            var srcRow = sy * width * 4;
            var dstRow = HeaderSize + y * stride;

            for (var x = 0; x < dstWidth; x++)
            {
                var sx = dstWidth == width ? x : (int)((long)x * width / dstWidth);
                var srcIdx = srcRow + sx * 4;
                var dstIdx = dstRow + x * 3;
                bytes[dstIdx] = rgba[srcIdx + 2];
                bytes[dstIdx + 1] = rgba[srcIdx + 1];
                bytes[dstIdx + 2] = rgba[srcIdx];
            }
        }

        return new("image/bmp", bytes);
    }

    private static void WriteHeader(Span<byte> span, int width, int signedHeight, int pixelBytes, int fileBytes)
    {
        span.Clear();
        span[0] = (byte)'B';
        span[1] = (byte)'M';
        BinaryPrimitives.WriteInt32LittleEndian(span[2..6], fileBytes);
        BinaryPrimitives.WriteInt32LittleEndian(span[10..14], HeaderSize);
        BinaryPrimitives.WriteInt32LittleEndian(span[14..18], 40);
        BinaryPrimitives.WriteInt32LittleEndian(span[18..22], width);
        BinaryPrimitives.WriteInt32LittleEndian(span[22..26], signedHeight);
        BinaryPrimitives.WriteInt16LittleEndian(span[26..28], 1);
        BinaryPrimitives.WriteInt16LittleEndian(span[28..30], 24);
        BinaryPrimitives.WriteInt32LittleEndian(span[34..38], pixelBytes);
    }
}
