namespace AlvorKit;

/// <summary>A seekable file-backed <see cref="IPcmStream"/> for streaming disk audio files.</summary>
internal class FilePcmStream(FileStream stream) : IPcmStream
{
    /// <inheritdoc />
    public long Length => stream.Length;

    /// <inheritdoc />
    public long Position
    {
        get => stream.Position;
        set => stream.Position = value;
    }

    /// <inheritdoc />
    public bool TryRead(Span<byte> output, out int read, out string error)
    {
        if (output.IsEmpty)
        {
            read = 0;
            error = "";
            return true;
        }

        try
        {
            read = stream.Read(output);
            error = "";
            return true;
        }
        catch (IOException ex)
        {
            read = 0;
            error = ex.Message;
            return false;
        }
    }

    /// <inheritdoc />
    public void Dispose() => stream.Dispose();

    /// <summary>Creates a <see cref="PcmStreamOpener"/> for shared read-only streaming of <paramref name="fullPath"/>.</summary>
    internal static PcmStreamOpener Opener(string fullPath)
    {
        return Open;

        bool Open([NotNullWhen(true)] out IPcmStream? opened, out string error)
        {
            try
            {
                var file = File.Open(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read);
                opened = new FilePcmStream(file);
                error = "";
                return true;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                opened = null;
                error = ex.Message;
                return false;
            }
        }
    }
}
