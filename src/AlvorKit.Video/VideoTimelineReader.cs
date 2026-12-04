namespace AlvorKit;

/// <summary>Locates and reads JSONL sidecar event timelines recorded alongside media files.</summary>
public static class VideoTimelineReader
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    /// <summary>Returns the canonical sidecar timeline path for <paramref name="mediaPath"/>.</summary>
    public static string SidecarPath(string mediaPath) => mediaPath + ".events.jsonl";

    /// <summary>Reads all timeline events from <paramref name="timelinePath"/>, or an empty list when absent.</summary>
    public static List<VideoTimelineEvent> Read(string timelinePath)
    {
        var results = new List<VideoTimelineEvent>();

        if (string.IsNullOrWhiteSpace(timelinePath) || !File.Exists(timelinePath))
            return results;

        foreach (var line in File.ReadLines(timelinePath))
        {
            if (string.IsNullOrWhiteSpace(line))
                continue;

            results.Add(JsonSerializer.Deserialize<VideoTimelineEvent>(line, JsonOptions));
        }

        return results;
    }

    /// <summary>Reads the sidecar timeline matching <paramref name="mediaPath"/> when present.</summary>
    public static List<VideoTimelineEvent> ReadForMedia(string mediaPath) => Read(SidecarPath(mediaPath));
}
