namespace AlvorKit;

/// <summary>Packs one or more square PNG-encoded frames into a Windows <c>.ico</c> container.</summary>
internal static class IconIcoWriter
{
    /// <summary>Size in bytes of the ICO <c>ICONDIR</c> file header.</summary>
    private const int HeaderSize = 6;
    /// <summary>Size in bytes of each <c>ICONDIRENTRY</c> directory entry.</summary>
    private const int EntrySize = 16;

    /// <summary>Writes PNG-encoded square frames into a Windows <c>.ico</c> binary buffer.</summary>
    internal static byte[] Write(ReadOnlySpan<(int Size, byte[] PngBytes)> frames)
    {
        if (frames.IsEmpty)
            throw new ArgumentException("At least one icon frame is required.", nameof(frames));

        var totalBytes = HeaderSize + frames.Length * EntrySize;

        for (var i = 0; i < frames.Length; i++)
            totalBytes += frames[i].PngBytes.Length;

        var buffer = new byte[totalBytes];
        var span = buffer.AsSpan();
        BinaryPrimitives.WriteUInt16LittleEndian(span[..2], 0);
        BinaryPrimitives.WriteUInt16LittleEndian(span.Slice(2, 2), 1);
        BinaryPrimitives.WriteUInt16LittleEndian(span.Slice(4, 2), (ushort)frames.Length);

        var dataOffset = HeaderSize + frames.Length * EntrySize;

        for (var i = 0; i < frames.Length; i++)
        {
            var (size, png) = frames[i];

            if (size <= 0 || size > 256)
                throw new ArgumentOutOfRangeException(nameof(frames), $"ICO frame size {size} must be in 1..256.");

            var entry = span.Slice(HeaderSize + i * EntrySize, EntrySize);
            var dimensionByte = size == 256 ? (byte)0 : (byte)size;
            entry[0] = dimensionByte;
            entry[1] = dimensionByte;
            entry[2] = 0;
            entry[3] = 0;
            BinaryPrimitives.WriteUInt16LittleEndian(entry.Slice(4, 2), 1);
            BinaryPrimitives.WriteUInt16LittleEndian(entry.Slice(6, 2), 32);
            BinaryPrimitives.WriteInt32LittleEndian(entry.Slice(8, 4), png.Length);
            BinaryPrimitives.WriteInt32LittleEndian(entry.Slice(12, 4), dataOffset);
            png.AsSpan().CopyTo(span.Slice(dataOffset, png.Length));
            dataOffset += png.Length;
        }

        return buffer;
    }
}
