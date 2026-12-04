namespace AlvorKit;

/// <summary>Appends frame-indexed <see cref="VideoTimelineEvent"/> lines to a JSONL sidecar file.</summary>
public class VideoTimelineWriter : IDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private readonly string path;
    private StreamWriter? writer;
    private int count;

    /// <summary>Gets the sidecar file path.</summary>
    public string Path => path;

    /// <summary>Gets the number of events written.</summary>
    public int Count => count;

    /// <summary>Creates or truncates a JSONL timeline sidecar file at <paramref name="path"/>.</summary>
    public VideoTimelineWriter(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            throw new ArgumentException("Timeline path must not be empty.", nameof(path));

        this.path = path;
        var directory = System.IO.Path.GetDirectoryName(path);

        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);

        writer = new(path, false, new UTF8Encoding(false));
    }

    /// <summary>Serializes and writes one event line to the sidecar file.</summary>
    public void Record(VideoTimelineEvent entry)
    {
        if (writer == null)
            return;

        writer.WriteLine(JsonSerializer.Serialize(entry, JsonOptions));
        count++;
    }

    /// <summary>Flushes buffered event lines to disk.</summary>
    public void Flush() => writer?.Flush();

    /// <summary>Flushes and closes the underlying file stream idempotently.</summary>
    public void Dispose()
    {
        if (writer == null)
            return;

        writer.Flush();
        writer.Dispose();
        writer = null;
    }
}
