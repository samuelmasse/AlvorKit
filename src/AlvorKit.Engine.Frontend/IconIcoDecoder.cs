namespace AlvorKit;

/// <summary>Decodes PNG-framed Windows <c>.ico</c> binary streams into multi-resolution RGBA8 window icon images.</summary>
internal static class IconIcoDecoder
{
    /// <summary>Size in bytes of the ICO <c>ICONDIR</c> file header.</summary>
    private const int HeaderSize = 6;
    /// <summary>Size in bytes of each <c>ICONDIRENTRY</c> directory entry.</summary>
    private const int EntrySize = 16;

    /// <summary>Leading PNG file signature bytes expected on each embedded ICO frame.</summary>
    private static readonly byte[] PngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    /// <summary>Decodes every PNG frame stored inside an ICO stream without taking ownership of the stream.</summary>
    internal static WindowIconImage[] Decode(Stream stream)
    {
        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        return Decode(memory.GetBuffer().AsSpan(0, (int)memory.Length));
    }

    /// <summary>Decodes every PNG frame stored inside a raw ICO byte span.</summary>
    internal static WindowIconImage[] Decode(ReadOnlySpan<byte> data)
    {
        if (data.Length < HeaderSize)
            throw new InvalidDataException("ICO data is shorter than the ICO header.");

        var reserved = BinaryPrimitives.ReadUInt16LittleEndian(data[..2]);
        var type = BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(2, 2));
        var count = BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(4, 2));

        if (reserved != 0 || type != 1 || count == 0)
            throw new InvalidDataException("ICO header is invalid or contains no icon frames.");

        if (data.Length < HeaderSize + count * EntrySize)
            throw new InvalidDataException("ICO directory extends past end of data.");

        var images = new WindowIconImage[count];

        for (var i = 0; i < count; i++)
        {
            var entry = data.Slice(HeaderSize + i * EntrySize, EntrySize);
            var byteLength = BinaryPrimitives.ReadInt32LittleEndian(entry.Slice(8, 4));
            var offset = BinaryPrimitives.ReadInt32LittleEndian(entry.Slice(12, 4));

            if (byteLength < PngSignature.Length || offset < HeaderSize || offset > data.Length - byteLength)
                throw new InvalidDataException($"ICO entry {i} points outside the icon buffer.");

            var payload = data.Slice(offset, byteLength);

            if (!payload[..PngSignature.Length].SequenceEqual(PngSignature))
                throw new InvalidDataException($"ICO entry {i} is not PNG-encoded.");

            var decoded = ImageResult.FromMemory(payload.ToArray(), ColorComponents.RedGreenBlueAlpha);
            var pixels = MemoryMarshal.Cast<byte, Vec4u8>(decoded.Data.AsSpan()).ToArray();
            images[i] = new(((uint)decoded.Width, (uint)decoded.Height), pixels);
        }

        return images;
    }
}
