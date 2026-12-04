namespace AlvorKit;

/// <summary>Owns active deterministic video, audio, and sidecar marker recording for an agent window host.</summary>
internal class AgentWindowRecorder(
    AgentGlfwWindowHost host,
    IFramebufferCapture capture,
    IOfflineAudioSinkHost? audioSinkHost,
    Func<Ffmpeg> ffmpegFactory) : IDisposable
{
    private VideoCaptureSession? session;
    private Vec2u expectedSize;
    private bool attachedAudio;

    /// <summary>Gets whether a recording session is currently active.</summary>
    internal bool IsRecording => session != null && session.IsOpen;

    /// <summary>Creates a recorder backed by the default FFmpeg backend.</summary>
    internal AgentWindowRecorder(
        AgentGlfwWindowHost host,
        IFramebufferCapture capture,
        IOfflineAudioSinkHost? audioSinkHost)
        : this(host, capture, audioSinkHost, static () => new FfmpegBackend()) { }

    /// <summary>Starts a new video recording session and returns the diagnostic status line.</summary>
    internal string Start(AgentRecordStartOptions request)
    {
        if (IsRecording)
            throw new InvalidOperationException("A video recording is already active. Call record-stop first.");

        if (string.IsNullOrWhiteSpace(request.Path))
            throw new ArgumentException("Recording output path must not be empty.", nameof(request));

        if (request.Fps is < 1 or > 120)
            throw new ArgumentOutOfRangeException(nameof(request), "Recording FPS must be between 1 and 120.");

        if (request.StrideTicks < 1)
            throw new ArgumentOutOfRangeException(nameof(request), "Recording stride must be at least 1.");

        var size = host.ClientSize;
        var profile = request.ResolveProfile();
        var enableAudio = request.RecordAudio && profile != VideoProfile.Gif;
        var encodeOptions = request.ToEncodeOptions(((int)size.X, (int)size.Y), enableAudio);
        var created = new VideoCaptureSession(ffmpegFactory());

        if (!created.TryOpen(request.Path, encodeOptions, out var error))
        {
            created.Dispose();
            throw new InvalidOperationException(error);
        }

        created.SetStrideTicks(request.StrideTicks);
        session = created;
        expectedSize = size;
        attachedAudio = false;

        if (enableAudio && audioSinkHost != null && created.AudioSink != null)
        {
            audioSinkHost.OfflineSink = created.AudioSink;
            attachedAudio = true;
        }

        return string.Format(
            CultureInfo.InvariantCulture,
            "record started path=\"{0}\" timeline=\"{1}\" size={2}x{3} fps={4} profile={5} stride={6} audio={7}",
            created.OutputPath,
            created.TimelinePath,
            size.X,
            size.Y,
            request.Fps,
            profile,
            request.StrideTicks,
            attachedAudio ? "true" : "false");
    }

    /// <summary>Advances the deterministic recording clock after one host update and captures due frames.</summary>
    internal void OnUpdate(double deltaSeconds)
    {
        if (session == null || !session.IsOpen)
            return;

        session.AdvanceClock(deltaSeconds, CaptureCurrentFrame);
    }

    /// <summary>Appends a frame-indexed sidecar marker to the active recording and returns the confirmation line.</summary>
    internal string Mark(string kind, string label, string? data)
    {
        if (session == null || !session.IsOpen)
            throw new InvalidOperationException("No active video recording. Call record-start first.");

        var frame = session.VideoFrames;
        session.Mark(kind, label, host.UpdateCount, host.Time, data);
        return string.Format(
            CultureInfo.InvariantCulture,
            "record mark frame={0} updates={1} time={2:0.####} kind={3} label=\"{4}\"",
            frame,
            host.UpdateCount,
            host.Time,
            kind,
            label);
    }

    /// <summary>Finalizes the active recording and returns the summary status line.</summary>
    internal string Stop()
    {
        if (session == null || !session.IsOpen)
            throw new InvalidOperationException("No active video recording.");

        return FinishActive();
    }

    /// <summary>Finalizes any open recording silently on command-loop exit or disposal.</summary>
    public void Dispose()
    {
        if (session == null)
            return;

        try
        {
            if (session.IsOpen)
                FinishActive();
        }
        finally
        {
            DetachAudio();
            session?.Dispose();
            session = null;
        }
    }

    private string FinishActive()
    {
        var active = session!;
        session = null;
        DetachAudio();

        var ok = active.TryFinish(out var summary, out var error);
        active.Dispose();

        if (!ok)
            throw new InvalidOperationException(error);

        return string.Format(
            CultureInfo.InvariantCulture,
            "record stopped path=\"{0}\" frames={1} audioFrames={2} videoSec={3:0.###} audioSec={4:0.###} avDelta={5:+0.###;-0.###;0} markers={6}",
            summary.OutputPath,
            summary.VideoFrames,
            summary.AudioFrames,
            summary.VideoDurationSeconds,
            summary.AudioDurationSeconds,
            summary.AvDeltaSeconds,
            summary.MarkerCount);
    }

    private void CaptureCurrentFrame()
    {
        if (session == null || !session.IsOpen)
            return;

        host.RenderAndCapture(WriteFramebuffer);
    }

    private void WriteFramebuffer()
    {
        if (session == null || !session.IsOpen)
            return;

        var size = host.ClientSize;

        if (size != expectedSize)
            return;

        var rgba = capture.CaptureRgba(size);
        session.WriteFrame(rgba);
    }

    private void DetachAudio()
    {
        if (!attachedAudio || audioSinkHost == null)
            return;

        audioSinkHost.OfflineSink = null;
        attachedAudio = false;
    }
}
