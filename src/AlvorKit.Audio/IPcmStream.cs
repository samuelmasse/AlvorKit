namespace AlvorKit;

/// <summary>A seekable byte stream representing decoded PCM or WAVE audio fed into miniaudio's virtual file system.</summary>
public interface IPcmStream : IDisposable
{
    /// <summary>Gets the total byte length of the stream.</summary>
    long Length { get; }

    /// <summary>Gets or sets the current byte offset within the stream.</summary>
    long Position { get; set; }

    /// <summary>Attempts to read bytes into <paramref name="output"/> without throwing on decoder or I/O failures.</summary>
    bool TryRead(Span<byte> output, out int read, out string error);
}
