namespace AlvorKit;

/// <summary>Formats VideoInspect results as compact JSON or human-readable summaries.</summary>
internal static class VideoInspectFormat
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    /// <summary>Writes <paramref name="value"/> as indented JSON.</summary>
    internal static void WriteJson<T>(TextWriter output, T value) =>
        output.WriteLine(JsonSerializer.Serialize(value, JsonOptions));

    /// <summary>Formats stream info as a readable summary.</summary>
    internal static void WriteInfo(TextWriter output, VideoInspectInfo info)
    {
        output.WriteLine($"Media:    {info.MediaPath}");
        output.WriteLine($"Video:    {info.Width}x{info.Height} @ {info.Fps:F3} fps | " +
            $"{info.VideoFrames} frames ({info.VideoDurationSeconds:F2}s)");
        output.WriteLine(info.HasAudio
            ? $"Audio:    {info.AudioSampleRate} Hz {info.AudioChannels}ch | " +
                $"{info.AudioFrames} frames ({info.AudioDurationSeconds:F2}s) | " +
                $"A/V delta={info.AvDeltaSeconds:+0.000;-0.000;0.000}s"
            : "Audio:    none");
        output.WriteLine($"Markers:  {info.MarkerCount}" +
            (info.TimelinePath.Length > 0 ? $" ({info.TimelinePath})" : ""));
    }

    /// <summary>Formats an anomaly scan report as a readable summary.</summary>
    internal static void WriteScan(TextWriter output, VideoScanReport report)
    {
        output.WriteLine($"Scan:     {report.MediaPath}");
        output.WriteLine($"Streams:  video={report.VideoFrames} ({report.VideoDurationSeconds:F2}s) " +
            $"audio={report.AudioFrames} ({report.AudioDurationSeconds:F2}s) " +
            $"avDelta={report.AvDeltaSeconds:+0.000;-0.000;0.000}s");
        output.WriteLine($"Video QA: black={report.BlackFrames} nearBlack={report.NearBlackFrames} " +
            $"flashes={report.FlashFrames} dups={report.DuplicateFrames} flickerSpikes={report.FlickerSpikes}");
        output.WriteLine($"Audio QA: rms={report.AverageRmsDb:F1} dBFS peak={report.PeakAudio:F3} " +
            $"clipped={report.ClippedAudioSamples} silentBuckets={report.SilentAudioBuckets}");
        output.WriteLine($"Spans:    {report.Spans.Length}");

        foreach (var span in report.Spans)
        {
            var markerText = span.NearestMarker != null ? $" marker={span.NearestMarker}" : "";
            output.WriteLine($"  [{span.Kind}] {span.StartSeconds:F2}s..{span.EndSeconds:F2}s " +
                $"(count={span.Count}){markerText}");
        }
    }

    /// <summary>Formats a pixel diff summary.</summary>
    internal static void WriteDiff(TextWriter output, VideoDiffResult diff)
    {
        output.WriteLine($"Diff:     frame={diff.FrameIndex} size={diff.Width}x{diff.Height} exactMatch={diff.ExactMatch}");
        output.WriteLine($"Metrics:  changedPixels={diff.ChangedPixels} maxDelta={diff.MaxChannelDelta} " +
            $"mae={diff.MeanAbsoluteError:F4} psnr={diff.PsnrDb:F2} dB");

        if (diff.HeatmapPath != null)
            output.WriteLine($"Heatmap:  {diff.HeatmapPath}");
    }
}
