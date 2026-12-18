namespace AlvorKit;

/// <summary>A seekable in-memory <see cref="IPcmStream"/> over encoded WAV, MP3, OGG, or FLAC audio bytes.</summary>
public class MemoryPcmStream(ReadOnlyMemory<byte> data) : IPcmStream
{
    private long position;

    /// <inheritdoc />
    public long Length => data.Length;

    /// <inheritdoc />
    public long Position
    {
        get => position;
        set => position = Math.Clamp(value, 0, data.Length);
    }

    /// <inheritdoc />
    public bool TryRead(Span<byte> output, out int read, out string error)
    {
        error = "";
        var remaining = data.Length - (int)position;

        if (remaining <= 0 || output.IsEmpty)
        {
            read = 0;
            return true;
        }

        var count = Math.Min(remaining, output.Length);
        data.Span.Slice((int)position, count).CopyTo(output);
        position += count;
        read = count;
        return true;
    }

    /// <summary>Creates a <see cref="PcmStreamOpener"/> backed by <paramref name="bytes"/>.</summary>
    public static PcmStreamOpener Opener(ReadOnlyMemory<byte> bytes)
    {
        return Open;

        bool Open([NotNullWhen(true)] out IPcmStream? stream, out string error)
        {
            stream = new MemoryPcmStream(bytes);
            error = "";
            return true;
        }
    }

    /// <summary>Reads an embedded resource from <paramref name="assembly"/> into memory for playback through <see cref="AudioVfs"/>.</summary>
    public static byte[] ReadEmbeddedResource(Assembly assembly, string resourceName)
    {
        using var stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new FileNotFoundException($"Embedded audio resource '{resourceName}' was not found.", resourceName);
        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        return memory.ToArray();
    }

    /// <inheritdoc />
    public void Dispose()
    {
    }
}
