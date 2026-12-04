namespace AlvorKit;

/// <summary>Audio encoding settings passed as part of <see cref="VideoEncodeOptions"/>.</summary>
/// <param name="Codec">Target audio codec, or <see cref="FfmpegAudioCodec.AudioCodecNone"/> to omit audio.</param>
/// <param name="SampleRate">Input interleaved float32 PCM sample rate in Hz, or 0 when audio is disabled.</param>
/// <param name="Channels">Input interleaved float32 PCM channel count (1 or 2), or 0 when audio is disabled.</param>
/// <param name="Bitrate">Target audio bitrate in bits per second, or 0 for the encoder default (192 kbps).</param>
public readonly record struct VideoAudioOptions(FfmpegAudioCodec Codec, int SampleRate, int Channels, int Bitrate)
{
    /// <summary>Gets an audio configuration with no audio stream.</summary>
    public static VideoAudioOptions None => new(FfmpegAudioCodec.AudioCodecNone, 0, 0, 0);

    /// <summary>Gets whether an audio stream is enabled.</summary>
    public bool Enabled => Codec != FfmpegAudioCodec.AudioCodecNone && SampleRate > 0 && Channels > 0;

    /// <summary>Creates an AAC audio stream configuration with the default bitrate.</summary>
    public static VideoAudioOptions Aac(int sampleRate, int channels) =>
        new(FfmpegAudioCodec.AudioCodecAac, sampleRate, channels, 0);

    /// <summary>Creates an AAC audio stream configuration with an explicit bitrate in bits per second.</summary>
    public static VideoAudioOptions Aac(int sampleRate, int channels, int bitrate) =>
        new(FfmpegAudioCodec.AudioCodecAac, sampleRate, channels, bitrate);

    /// <summary>Creates an uncompressed 16-bit PCM audio stream configuration.</summary>
    public static VideoAudioOptions Pcm(int sampleRate, int channels) =>
        new(FfmpegAudioCodec.AudioCodecPcmS16le, sampleRate, channels, 0);
}
