namespace AlvorKit;

/// <summary>Configuration used to open a <see cref="VideoEncoder"/>.</summary>
/// <param name="Size">Video frame dimensions in pixels (positive; even for YUV 4:2:0 codecs).</param>
/// <param name="FpsNum">Nominal frame rate numerator (for example 30 or 60).</param>
/// <param name="FpsDen">Nominal frame rate denominator (for example 1).</param>
/// <param name="VideoBitrate">Target video bitrate in bits per second, or 0 for a resolution-scaled default.</param>
/// <param name="FlipVertical">True when input RGBA8 rows are bottom-up (OpenGL framebuffer layout).</param>
/// <param name="VideoCodec">Requested video codec, or <see cref="FfmpegVideoCodec.VideoCodecAuto"/> for default.</param>
/// <param name="Audio">Optional audio track configuration.</param>
public readonly record struct VideoEncodeOptions(
    Vec2i Size,
    int FpsNum,
    int FpsDen,
    int VideoBitrate,
    bool FlipVertical,
    FfmpegVideoCodec VideoCodec,
    VideoAudioOptions Audio)
{
    /// <summary>Creates default MP4/H.264 video-only encoding options for top-down RGBA8 frames.</summary>
    public static VideoEncodeOptions Mp4(Vec2i size, int fps) =>
        new(size, fps, 1, 0, false, FfmpegVideoCodec.VideoCodecAuto, VideoAudioOptions.None);

    /// <summary>Creates MP4/H.264 video-only encoding options with an explicit target bitrate.</summary>
    public static VideoEncodeOptions Mp4(Vec2i size, int fps, int videoBitrate) =>
        new(size, fps, 1, videoBitrate, false, FfmpegVideoCodec.VideoCodecAuto, VideoAudioOptions.None);

    /// <summary>Creates MP4/H.264 + AAC encoding options for top-down RGBA8 frames and float32 PCM audio.</summary>
    public static VideoEncodeOptions Mp4WithAudio(Vec2i size, int fps, int sampleRate, int channels) =>
        new(size, fps, 1, 0, false, FfmpegVideoCodec.VideoCodecAuto, VideoAudioOptions.Aac(sampleRate, channels));

    /// <summary>Creates animated GIF encoding options for top-down RGBA8 frames.</summary>
    public static VideoEncodeOptions Gif(Vec2i size, int fps) =>
        new(size, fps, 1, 0, false, FfmpegVideoCodec.VideoCodecGif, VideoAudioOptions.None);

    /// <summary>Creates lossless FFV1 MKV video-only encoding options for top-down RGBA8 frames.</summary>
    public static VideoEncodeOptions MkvLossless(Vec2i size, int fps) =>
        new(size, fps, 1, 0, false, FfmpegVideoCodec.VideoCodecFfv1, VideoAudioOptions.None);

    /// <summary>Creates lossless FFV1 + uncompressed PCM MKV encoding options for top-down RGBA8 frames and float32 PCM audio.</summary>
    public static VideoEncodeOptions MkvLosslessWithAudio(Vec2i size, int fps, int sampleRate, int channels) =>
        new(size, fps, 1, 0, false, FfmpegVideoCodec.VideoCodecFfv1, VideoAudioOptions.Pcm(sampleRate, channels));

    /// <summary>Creates HEVC/MP4 video-only encoding options with an explicit target bitrate.</summary>
    public static VideoEncodeOptions Hevc(Vec2i size, int fps, int videoBitrate) =>
        new(size, fps, 1, videoBitrate, false, FfmpegVideoCodec.VideoCodecHevc, VideoAudioOptions.None);

    /// <summary>Creates HEVC/MP4 + AAC encoding options with an explicit video bitrate.</summary>
    public static VideoEncodeOptions HevcWithAudio(Vec2i size, int fps, int videoBitrate, int sampleRate, int channels) =>
        new(size, fps, 1, videoBitrate, false, FfmpegVideoCodec.VideoCodecHevc, VideoAudioOptions.Aac(sampleRate, channels, 256_000));

    /// <summary>Computes a high-quality review bitrate scaled to frame area (~22 Mbps at 720p, ~50 Mbps at 1080p).</summary>
    public static int ReviewBitrate(Vec2i size) =>
        (int)Math.Clamp((long)Math.Max(1, size.X) * Math.Max(1, size.Y) * 24L, 8_000_000L, 80_000_000L);

    /// <summary>Returns the default container file extension for <paramref name="profile"/>.</summary>
    public static string DefaultExtension(VideoProfile profile) => profile switch
    {
        VideoProfile.Lossless => ".mkv",
        VideoProfile.Gif => ".gif",
        _ => ".mp4"
    };

    /// <summary>Creates video-only encoding options matching <paramref name="profile"/>.</summary>
    public static VideoEncodeOptions ForProfile(VideoProfile profile, Vec2i size, int fps) => profile switch
    {
        VideoProfile.Lossless => MkvLossless(size, fps),
        VideoProfile.Gif => Gif(size, fps),
        _ => Mp4(size, fps, ReviewBitrate(size))
    };

    /// <summary>Creates encoding options matching <paramref name="profile"/> with audio when the profile supports it.</summary>
    public static VideoEncodeOptions ForProfile(
        VideoProfile profile,
        Vec2i size,
        int fps,
        int audioSampleRate,
        int audioChannels)
    {
        return profile switch
        {
            VideoProfile.Lossless => MkvLosslessWithAudio(size, fps, audioSampleRate, audioChannels),
            VideoProfile.Gif => Gif(size, fps),
            _ => new(
                size,
                fps,
                1,
                ReviewBitrate(size),
                false,
                FfmpegVideoCodec.VideoCodecAuto,
                VideoAudioOptions.Aac(audioSampleRate, audioChannels, 256_000))
        };
    }

    internal FfmpegVideoEncodeConfig ToNative() => new()
    {
        Width = Size.X,
        Height = Size.Y,
        FpsNum = FpsNum,
        FpsDen = FpsDen,
        VideoBitrate = VideoBitrate,
        FlipY = FlipVertical ? 1 : 0,
        VideoCodec = VideoCodec,
        AudioCodec = Audio.Codec,
        AudioSampleRate = Audio.SampleRate,
        AudioChannels = Audio.Channels,
        AudioBitrate = Audio.Bitrate
    };
}
