namespace AlvorKit;

/// <summary>Parsed options for the agent <c>record-start</c> command.</summary>
/// <param name="Path">Destination video file path.</param>
/// <param name="Fps">Target video frame rate in frames per second.</param>
/// <param name="Profile">Optional high-level profile override; inferred from file extension when null.</param>
/// <param name="Codec">Optional explicit codec override.</param>
/// <param name="Bitrate">Optional explicit video bitrate in bits per second, or 0 for profile default.</param>
/// <param name="StrideTicks">Simulation ticks per captured frame (1 for real-time lockstep cadence).</param>
/// <param name="RecordAudio">Whether to capture offline PCM audio when an audio sink host is attached.</param>
internal readonly record struct AgentRecordStartOptions(
    string Path,
    int Fps,
    VideoProfile? Profile,
    FfmpegVideoCodec? Codec,
    int Bitrate,
    int StrideTicks,
    bool RecordAudio)
{
    /// <summary>Resolves the effective <see cref="VideoProfile"/> from explicit override or destination extension.</summary>
    internal VideoProfile ResolveProfile()
    {
        if (Profile.HasValue)
            return Profile.Value;

        var ext = System.IO.Path.GetExtension(Path);

        if (ext.Equals(".mkv", StringComparison.OrdinalIgnoreCase))
            return VideoProfile.Lossless;

        if (ext.Equals(".gif", StringComparison.OrdinalIgnoreCase))
            return VideoProfile.Gif;

        return VideoProfile.Review;
    }

    /// <summary>Builds <see cref="VideoEncodeOptions"/> for <paramref name="size"/> and resolved audio availability.</summary>
    internal VideoEncodeOptions ToEncodeOptions(Vec2i size, bool enableAudio)
    {
        var profile = ResolveProfile();
        var options = enableAudio && profile != VideoProfile.Gif
            ? VideoEncodeOptions.ForProfile(profile, size, Fps, 44100, 2)
            : VideoEncodeOptions.ForProfile(profile, size, Fps);

        if (Codec.HasValue)
            options = options with { VideoCodec = Codec.Value };

        if (Bitrate > 0 && options.VideoCodec != FfmpegVideoCodec.VideoCodecFfv1)
            options = options with { VideoBitrate = Bitrate };

        return options;
    }
}
