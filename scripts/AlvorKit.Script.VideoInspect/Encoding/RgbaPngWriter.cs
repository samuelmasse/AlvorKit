namespace AlvorKit;

/// <summary>Pixel-exact top-down RGBA8 PNG writer and image crop/downscale utilities.</summary>
internal static class RgbaPngWriter
{
    private static readonly uint[] CrcTable = BuildCrcTable();
    private static readonly byte[] Signature = [137, 80, 78, 71, 13, 10, 26, 10];

    /// <summary>Writes top-down tightly packed RGBA8 pixels as an uncompressed-filter PNG file.</summary>
    internal static void WriteFile(string path, Vec2i size, ReadOnlySpan<byte> rgba)
    {
        var directory = Path.GetDirectoryName(path);

        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);

        using var stream = File.Create(path);
        Write(stream, size, rgba);
    }

    /// <summary>Writes top-down tightly packed RGBA8 pixels as PNG to <paramref name="stream"/>.</summary>
    internal static void Write(Stream stream, Vec2i size, ReadOnlySpan<byte> rgba)
    {
        if (size.X <= 0 || size.Y <= 0)
            throw new ArgumentOutOfRangeException(nameof(size), "PNG dimensions must be positive.");

        stream.Write(Signature);

        Span<byte> ihdr = stackalloc byte[13];
        BinaryPrimitives.WriteInt32BigEndian(ihdr[..4], size.X);
        BinaryPrimitives.WriteInt32BigEndian(ihdr[4..8], size.Y);
        ihdr[8] = 8;
        ihdr[9] = 6;
        WriteChunk(stream, "IHDR"u8, ihdr);

        using var compressed = new MemoryStream();

        using (var zlib = new ZLibStream(compressed, CompressionLevel.Fastest, true))
        {
            var rowBytes = size.X * 4;
            var row = new byte[rowBytes + 1];

            for (var y = 0; y < size.Y; y++)
            {
                rgba.Slice(y * rowBytes, rowBytes).CopyTo(row.AsSpan(1));
                zlib.Write(row);
            }
        }

        WriteChunk(stream, "IDAT"u8, compressed.GetBuffer().AsSpan(0, (int)compressed.Length));
        WriteChunk(stream, "IEND"u8, []);
    }

    /// <summary>Extracts an exact rectangular RGBA8 sub-region.</summary>
    internal static byte[] Crop(ReadOnlySpan<byte> rgba, Vec2i sourceSize, Vec2i origin, Vec2i cropSize)
    {
        if (origin.X < 0 || origin.Y < 0 || cropSize.X <= 0 || cropSize.Y <= 0 ||
            origin.X + cropSize.X > sourceSize.X || origin.Y + cropSize.Y > sourceSize.Y)
            throw new ArgumentOutOfRangeException(nameof(cropSize), "Crop rectangle lies outside frame bounds.");

        var output = new byte[cropSize.X * cropSize.Y * 4];
        var srcRowBytes = sourceSize.X * 4;
        var dstRowBytes = cropSize.X * 4;

        for (var y = 0; y < cropSize.Y; y++)
        {
            var srcOffset = ((origin.Y + y) * srcRowBytes) + (origin.X * 4);
            rgba.Slice(srcOffset, dstRowBytes).CopyTo(output.AsSpan(y * dstRowBytes, dstRowBytes));
        }

        return output;
    }

    /// <summary>Downscales a top-down RGBA8 frame with nearest sampling for fast contact sheets.</summary>
    internal static byte[] Downscale(ReadOnlySpan<byte> rgba, Vec2i sourceSize, Vec2i targetSize)
    {
        var output = new byte[targetSize.X * targetSize.Y * 4];

        for (var y = 0; y < targetSize.Y; y++)
        {
            var sy = Math.Min(sourceSize.Y - 1, (int)((long)y * sourceSize.Y / targetSize.Y));

            for (var x = 0; x < targetSize.X; x++)
            {
                var sx = Math.Min(sourceSize.X - 1, (int)((long)x * sourceSize.X / targetSize.X));
                var srcIndex = (sy * sourceSize.X + sx) * 4;
                var dstIndex = (y * targetSize.X + x) * 4;
                output[dstIndex] = rgba[srcIndex];
                output[dstIndex + 1] = rgba[srcIndex + 1];
                output[dstIndex + 2] = rgba[srcIndex + 2];
                output[dstIndex + 3] = 255;
            }
        }

        return output;
    }

    private static void WriteChunk(Stream stream, ReadOnlySpan<byte> type, ReadOnlySpan<byte> data)
    {
        Span<byte> header = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(header, data.Length);
        stream.Write(header);
        stream.Write(type);
        stream.Write(data);

        var crc = 0xFFFFFFFFu;

        foreach (var value in type)
            crc = CrcTable[(crc ^ value) & 0xFF] ^ (crc >> 8);

        foreach (var value in data)
            crc = CrcTable[(crc ^ value) & 0xFF] ^ (crc >> 8);

        BinaryPrimitives.WriteUInt32BigEndian(header, crc ^ 0xFFFFFFFFu);
        stream.Write(header);
    }

    private static uint[] BuildCrcTable()
    {
        var table = new uint[256];

        for (var n = 0u; n < 256u; n++)
        {
            var value = n;

            for (var bit = 0; bit < 8; bit++)
                value = (value & 1u) != 0u ? 0xEDB88320u ^ (value >> 1) : value >> 1;

            table[n] = value;
        }

        return table;
    }
}
