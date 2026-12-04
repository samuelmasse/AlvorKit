namespace AlvorKit;

/// <summary>Decoded container stream dimensions, frame rate, duration, and output audio format.</summary>
/// <param name="Size">Video frame dimensions in pixels, or zero when no video stream exists.</param>
/// <param name="FpsNum">Nominal frame rate numerator, or 0 when unknown.</param>
/// <param name="FpsDen">Nominal frame rate denominator, or 1 when unknown.</param>
/// <param name="Duration">Container duration, or <see cref="TimeSpan.Zero"/> when unknown.</param>
/// <param name="HasVideo">True when a decodable video stream is present.</param>
/// <param name="HasAudio">True when a decodable audio stream is present.</param>
/// <param name="AudioSampleRate">Output audio sample rate in Hz.</param>
/// <param name="AudioChannels">Output audio channel count.</param>
public readonly record struct VideoInfo(
    Vec2i Size,
    int FpsNum,
    int FpsDen,
    TimeSpan Duration,
    bool HasVideo,
    bool HasAudio,
    int AudioSampleRate,
    int AudioChannels)
{
    /// <summary>Gets the nominal video frame rate in frames per second, or 0 when unknown.</summary>
    public double FrameRate => FpsDen > 0 ? (double)FpsNum / FpsDen : 0.0;

    /// <summary>Gets the tightly packed RGBA8 row stride in bytes for one decoded video frame.</summary>
    public int RgbaStrideBytes => Size.X * 4;

    /// <summary>Gets the tightly packed RGBA8 byte count for one decoded video frame.</summary>
    public int RgbaByteCount => Size.X * Size.Y * 4;

    internal static VideoInfo FromNative(in FfmpegVideoInfo native) => new(
        (native.Width, native.Height),
        native.FpsNum,
        native.FpsDen,
        native.DurationUs > 0 ? TimeSpan.FromTicks(native.DurationUs * TimeSpan.TicksPerMicrosecond) : TimeSpan.Zero,
        native.HasVideo != 0,
        native.HasAudio != 0,
        native.AudioSampleRate,
        native.AudioChannels);
}
