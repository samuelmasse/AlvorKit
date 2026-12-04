namespace AlvorKit;

/// <summary>Creates AlvorSense commands for deterministic video recording and sidecar timeline markers.</summary>
internal static class AgentWindowRecordCommands
{
    /// <summary>Adds video recording commands to the root agent command.</summary>
    internal static void AddTo(RootCommand root, AgentWindowCommandProtocol protocol)
    {
        root.Subcommands.Add(CreateRecordStartCommand(protocol));
        root.Subcommands.Add(CreateRecordMarkCommand(protocol));
        root.Subcommands.Add(CreateRecordStopCommand(protocol));
    }

    private static Command CreateRecordStartCommand(AgentWindowCommandProtocol protocol)
    {
        var path = new Argument<string>("path") { Description = "Output video file path (.mkv, .mp4, or .gif)." };
        var fps = new Option<int>("--fps") { Description = "Target video frame rate (1..120).", DefaultValueFactory = static _ => 30 };
        var profile = new Option<string?>("--profile") { Description = "Encoding preset: review, lossless, or gif." };
        var codec = new Option<string?>("--codec") { Description = "Explicit video codec: auto, h264, hevc, mpeg4, ffv1, or gif." };
        var bitrate = new Option<int>("--bitrate") { Description = "Explicit target video bitrate in bits per second.", DefaultValueFactory = static _ => 0 };
        var stride = new Option<int>("--stride") { Description = "Simulation ticks per captured frame (1 for real-time).", DefaultValueFactory = static _ => 1 };
        var audio = new Option<bool>("--audio") { Description = "Record offline audio into the video container." };
        var command = new Command("record-start", "Start deterministic video recording with a frame-indexed sidecar timeline.");
        command.Arguments.Add(path);
        command.Options.Add(fps);
        command.Options.Add(profile);
        command.Options.Add(codec);
        command.Options.Add(bitrate);
        command.Options.Add(stride);
        command.Options.Add(audio);
        command.SetAction(parseResult =>
        {
            var resolvedProfile = ParseProfile(parseResult.GetValue(profile));
            var resolvedCodec = ParseCodec(parseResult.GetValue(codec));
            protocol.RecordStart(new(
                parseResult.GetValue(path) ?? string.Empty,
                parseResult.GetValue(fps),
                resolvedProfile,
                resolvedCodec,
                parseResult.GetValue(bitrate),
                parseResult.GetValue(stride),
                parseResult.GetValue(audio)));
        });
        return command;
    }

    private static Command CreateRecordMarkCommand(AgentWindowCommandProtocol protocol)
    {
        var label = new Argument<string[]>("label")
        {
            Arity = ArgumentArity.OneOrMore,
            Description = "Marker label written into the frame-indexed sidecar timeline."
        };
        var kind = new Option<string>("--kind") { Description = "Event kind category.", DefaultValueFactory = static _ => "mark" };
        var data = new Option<string?>("--data") { Description = "Optional payload text or JSON." };
        var command = new Command("record-mark", "Append a frame-indexed marker to the active recording sidecar.");
        command.Arguments.Add(label);
        command.Options.Add(kind);
        command.Options.Add(data);
        command.SetAction(parseResult =>
        {
            var words = parseResult.GetValue(label);
            var text = words == null || words.Length == 0 ? string.Empty : string.Join(' ', words);
            protocol.RecordMark(parseResult.GetValue(kind) ?? "mark", text, parseResult.GetValue(data));
        });
        return command;
    }

    private static Command CreateRecordStopCommand(AgentWindowCommandProtocol protocol)
    {
        var command = new Command("record-stop", "Finalize the active video recording and flush its trailer.");
        command.SetAction(_ => protocol.RecordStop());
        return command;
    }

    private static VideoProfile? ParseProfile(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        return value.Trim().ToLowerInvariant() switch
        {
            "review" => VideoProfile.Review,
            "lossless" => VideoProfile.Lossless,
            "gif" => VideoProfile.Gif,
            _ => throw new ArgumentException($"Unknown video profile '{value}'. Expected review, lossless, or gif.")
        };
    }

    private static FfmpegVideoCodec? ParseCodec(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        return value.Trim().ToLowerInvariant() switch
        {
            "auto" => FfmpegVideoCodec.VideoCodecAuto,
            "h264" => FfmpegVideoCodec.VideoCodecH264,
            "hevc" => FfmpegVideoCodec.VideoCodecHevc,
            "mpeg4" => FfmpegVideoCodec.VideoCodecMpeg4,
            "ffv1" => FfmpegVideoCodec.VideoCodecFfv1,
            "gif" => FfmpegVideoCodec.VideoCodecGif,
            _ => throw new ArgumentException($"Unknown video codec '{value}'. Expected auto, h264, hevc, mpeg4, ffv1, or gif.")
        };
    }
}
