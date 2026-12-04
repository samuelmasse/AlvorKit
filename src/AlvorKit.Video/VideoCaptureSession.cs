namespace AlvorKit;

/// <summary>Coordinates a <see cref="VideoEncoder"/>, fixed-FPS frame cadence, and frame-indexed sidecar timeline.</summary>
public class VideoCaptureSession(Ffmpeg ffmpeg) : IDisposable
{
    private const double CadenceEpsilon = 1e-6;

    private readonly VideoEncoder encoder = new(ffmpeg);
    private VideoTimelineWriter? timeline;
    private CaptureClock clock;

    /// <summary>Gets whether the session is actively recording.</summary>
    public bool IsOpen => encoder.IsOpen;

    /// <summary>Gets the target output media path, if opened.</summary>
    public string? OutputPath => encoder.OutputPath;

    /// <summary>Gets the JSONL sidecar path, if opened.</summary>
    public string? TimelinePath => timeline?.Path;

    /// <summary>Gets the active audio sink when recording audio, or null for video-only sessions.</summary>
    public IPcmAudioSink? AudioSink => encoder.IsOpen && clock.HasAudio ? encoder : null;

    /// <summary>Gets the number of encoded video frames.</summary>
    public long VideoFrames => encoder.FramesWritten;

    /// <summary>Gets the number of encoded PCM audio frames.</summary>
    public long AudioFrames => encoder.AudioFramesWritten;

    /// <summary>Gets the number of sidecar events written.</summary>
    public int MarkerCount => timeline?.Count ?? 0;

    /// <summary>Opens the video encoder and sidecar timeline writer, throwing on failure.</summary>
    public void Open(string path, VideoEncodeOptions options)
    {
        if (!TryOpen(path, options, out var error))
            throw new InvalidDataException(error);
    }

    /// <summary>Attempts to open the video encoder and sidecar timeline writer without throwing.</summary>
    public bool TryOpen(string path, VideoEncodeOptions options, out string error)
    {
        if (!encoder.TryOpen(path, options, out error))
            return false;

        timeline?.Dispose();
        timeline = new(VideoTimelineReader.SidecarPath(path));
        clock = new()
        {
            FrameInterval = (double)options.FpsDen / options.FpsNum,
            Accumulated = 0.0,
            HasAudio = options.Audio.Enabled,
            StrideTicks = 1,
            PendingTicks = 0
        };
        return true;
    }

    /// <summary>Configures a tick stride for fast-forward video-only captures (1 for real-time cadence).</summary>
    public void SetStrideTicks(int strideTicks)
    {
        if (strideTicks < 1)
            throw new ArgumentOutOfRangeException(nameof(strideTicks), "Video stride must be at least 1.");

        clock.StrideTicks = strideTicks;
    }

    /// <summary>Advances the deterministic capture clock by <paramref name="deltaSeconds"/> and invokes <paramref name="captureFrame"/> on cadence.</summary>
    public int AdvanceClock(double deltaSeconds, Action captureFrame)
    {
        if (!encoder.IsOpen || deltaSeconds <= 0.0)
            return 0;

        if (clock.StrideTicks > 1)
        {
            clock.PendingTicks++;

            if (clock.PendingTicks < clock.StrideTicks)
                return 0;

            clock.PendingTicks = 0;
            captureFrame();
            return 1;
        }

        clock.Accumulated += deltaSeconds;
        var emitted = 0;

        while (clock.Accumulated + CadenceEpsilon >= clock.FrameInterval)
        {
            clock.Accumulated -= clock.FrameInterval;

            if (clock.Accumulated < 0.0)
                clock.Accumulated = 0.0;

            captureFrame();
            emitted++;
        }

        return emitted;
    }

    /// <summary>Encodes one tightly packed RGBA8 video frame into the active stream.</summary>
    public void WriteFrame(ReadOnlySpan<byte> rgba) => encoder.WriteVideoFrame(rgba);

    /// <summary>Records one frame-indexed marker into the JSONL sidecar timeline.</summary>
    public void Mark(string kind, string label, int updateCount, double simSeconds) =>
        Mark(kind, label, updateCount, simSeconds, null);

    /// <summary>Records one frame-indexed marker with optional payload data into the JSONL sidecar timeline.</summary>
    public void Mark(string kind, string label, int updateCount, double simSeconds, string? data)
    {
        if (timeline == null)
            return;

        timeline.Record(new(
            encoder.FramesWritten,
            encoder.VideoDurationSeconds,
            updateCount,
            simSeconds,
            kind,
            label,
            data));
    }

    /// <summary>Flushes and closes the video stream and sidecar timeline, throwing on failure.</summary>
    public VideoCaptureSummary Finish()
    {
        if (!TryFinish(out var summary, out var error))
            throw new InvalidDataException(error);

        return summary;
    }

    /// <summary>Attempts to flush and close the video stream and sidecar timeline.</summary>
    public bool TryFinish(out VideoCaptureSummary summary, out string error)
    {
        var outputPath = encoder.OutputPath ?? "";
        var timelinePath = timeline?.Path ?? "";
        var markers = timeline?.Count ?? 0;
        var ok = encoder.TryFinish(out error);
        var videoFrames = encoder.FramesWritten;
        var audioFrames = encoder.AudioFramesWritten;
        var videoSeconds = encoder.VideoDurationSeconds;
        var audioSeconds = encoder.AudioDurationSeconds;
        var failure = encoder.Failure;

        timeline?.Dispose();
        timeline = null;
        summary = new(outputPath, timelinePath, videoFrames, audioFrames, videoSeconds, audioSeconds, markers, failure);
        return ok;
    }

    /// <summary>Releases encoder and sidecar timeline resources idempotently.</summary>
    public void Dispose()
    {
        timeline?.Dispose();
        timeline = null;
        encoder.Dispose();
    }

    private struct CaptureClock
    {
        public double FrameInterval;
        public double Accumulated;
        public bool HasAudio;
        public int StrideTicks;
        public int PendingTicks;
    }
}
