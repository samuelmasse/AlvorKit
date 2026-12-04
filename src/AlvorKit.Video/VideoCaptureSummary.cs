namespace AlvorKit;

/// <summary>Final video, audio, sync, and marker counts produced by a completed <see cref="VideoCaptureSession"/>.</summary>
/// <param name="OutputPath">Encoded media file path.</param>
/// <param name="TimelinePath">JSONL sidecar timeline path, or empty when no markers were written.</param>
/// <param name="VideoFrames">Total video frames encoded.</param>
/// <param name="AudioFrames">Total PCM audio frames encoded.</param>
/// <param name="VideoDurationSeconds">Encoded video duration in seconds.</param>
/// <param name="AudioDurationSeconds">Encoded audio duration in seconds.</param>
/// <param name="MarkerCount">Number of sidecar timeline events recorded.</param>
/// <param name="Failure">First asynchronous capture failure, if any.</param>
public readonly record struct VideoCaptureSummary(
    string OutputPath,
    string TimelinePath,
    long VideoFrames,
    long AudioFrames,
    double VideoDurationSeconds,
    double AudioDurationSeconds,
    int MarkerCount,
    string? Failure)
{
    /// <summary>Gets audio duration minus video duration in seconds, or 0 when no audio was recorded.</summary>
    public double AvDeltaSeconds => AudioFrames > 0 ? AudioDurationSeconds - VideoDurationSeconds : 0.0;
}
