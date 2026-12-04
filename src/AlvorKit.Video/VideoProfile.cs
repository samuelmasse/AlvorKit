namespace AlvorKit;

/// <summary>High-level video encoding preset selecting container, codec, bitrate, and audio defaults.</summary>
public enum VideoProfile
{
    /// <summary>High-bitrate H.264/MP4 (+ AAC when audio is enabled) tuned for crisp human review.</summary>
    Review = 0,
    /// <summary>Bit-exact lossless FFV1 RGB (+ uncompressed PCM S16LE when audio is enabled) in Matroska MKV.</summary>
    Lossless = 1,
    /// <summary>Animated GIF (video-only).</summary>
    Gif = 2
}
