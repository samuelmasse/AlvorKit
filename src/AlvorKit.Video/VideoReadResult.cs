namespace AlvorKit;

/// <summary>Payload metadata returned by <see cref="VideoDecoder.ReadNext(Span{byte}, int, Span{float})"/>.</summary>
/// <param name="Kind">Kind of payload written or stream state reached.</param>
/// <param name="AudioFrames">Number of interleaved audio frames written when <paramref name="Kind"/> is audio.</param>
/// <param name="Timestamp">Presentation timestamp of the decoded video frame or audio chunk.</param>
public readonly record struct VideoReadResult(FfmpegFrameKind Kind, int AudioFrames, TimeSpan Timestamp)
{
    /// <summary>Gets whether the read produced a decoded RGBA8 video frame.</summary>
    public bool IsVideo => Kind == FfmpegFrameKind.FrameKindVideo;

    /// <summary>Gets whether the read produced a decoded interleaved float32 PCM audio chunk.</summary>
    public bool IsAudio => Kind == FfmpegFrameKind.FrameKindAudio;

    /// <summary>Gets whether the decoder reached the end of the media stream.</summary>
    public bool IsEndOfStream => Kind == FfmpegFrameKind.FrameKindEof;
}
