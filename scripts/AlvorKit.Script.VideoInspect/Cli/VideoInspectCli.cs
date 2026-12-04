namespace AlvorKit;

/// <summary>System.CommandLine command tree for <c>AlvorKit.Script.VideoInspect</c>.</summary>
internal static class VideoInspectCli
{
    /// <summary>Parses and invokes command-line arguments, returning the process exit code.</summary>
    internal static int Run(string[] args, TextWriter output) =>
        CreateRootCommand(output).Parse(args).Invoke();

    /// <summary>Builds the root command and all inspection subcommands.</summary>
    internal static RootCommand CreateRootCommand(TextWriter output)
    {
        var root = new RootCommand("Inspect AlvorKit video recordings, extract exact frames/audio, and run automated QA scans.");
        root.Subcommands.Add(CreateInfoCommand(output));
        root.Subcommands.Add(CreateFrameCommand(output));
        root.Subcommands.Add(CreateSheetCommand(output));
        root.Subcommands.Add(CreateScanCommand(output));
        root.Subcommands.Add(CreateDiffCommand(output));
        root.Subcommands.Add(CreateAudioCommand(output));
        root.Subcommands.Add(CreateMarkersCommand(output));
        return root;
    }

    private static Command CreateInfoCommand(TextWriter output)
    {
        var media = new Argument<string>("media") { Description = "Path to input MKV, MP4, or GIF media file." };
        var json = new Option<bool>("--json") { Description = "Emit structured JSON output." };
        var cmd = new Command("info", "Print stream metadata, exact frame/audio counts, A/V sync delta, and sidecar marker count.");
        cmd.Arguments.Add(media);
        cmd.Options.Add(json);
        cmd.SetAction(parse =>
        {
            var result = VideoFrameExtractor.ReadInfo(parse.GetRequiredValue(media));

            if (parse.GetValue(json))
                VideoInspectFormat.WriteJson(output, result);
            else VideoInspectFormat.WriteInfo(output, result);
        });
        return cmd;
    }

    private static Command CreateFrameCommand(TextWriter output)
    {
        var media = new Argument<string>("media") { Description = "Path to input media file." };
        var outFile = new Option<string>("--out") { Description = "Destination PNG path.", Required = true };
        var index = new Option<long?>("--index") { Description = "Zero-based target video frame index." };
        var time = new Option<double?>("--time") { Description = "Target timestamp in seconds." };
        var marker = new Option<string?>("--marker") { Description = "Sidecar marker label substring to jump to." };
        var crop = new Option<string?>("--crop") { Description = "Optional 1:1 pixel crop rectangle as x,y,w,h." };
        var json = new Option<bool>("--json") { Description = "Emit structured JSON output." };
        var cmd = new Command("frame", "Extract one pixel-exact PNG frame by index, timestamp, or sidecar marker.");
        cmd.Arguments.Add(media);
        cmd.Options.Add(outFile);
        cmd.Options.Add(index);
        cmd.Options.Add(time);
        cmd.Options.Add(marker);
        cmd.Options.Add(crop);
        cmd.Options.Add(json);
        cmd.SetAction(parse =>
        {
            var cropText = parse.GetValue(crop);
            VideoCropRect? parsedCrop = string.IsNullOrWhiteSpace(cropText) ? null : VideoCropRect.Parse(cropText);
            var result = VideoFrameExtractor.ExtractFrame(
                parse.GetRequiredValue(media),
                parse.GetRequiredValue(outFile),
                parse.GetValue(index),
                parse.GetValue(time),
                parse.GetValue(marker),
                parsedCrop);

            if (parse.GetValue(json))
                VideoInspectFormat.WriteJson(output, result);
            else output.WriteLine($"Extracted frame={result.FrameIndex} pts={result.PtsSeconds:F3}s ({result.Width}x{result.Height}) -> {result.OutputPath}");
        });
        return cmd;
    }

    private static Command CreateSheetCommand(TextWriter output)
    {
        var media = new Argument<string>("media") { Description = "Path to input media file." };
        var outDir = new Option<string>("--out") { Description = "Destination directory for PNG sheets and manifest.json.", Required = true };
        var start = new Option<double>("--start") { Description = "Start timestamp in seconds.", DefaultValueFactory = static _ => 0.0 };
        var end = new Option<double?>("--end") { Description = "Optional end timestamp in seconds." };
        var step = new Option<double>("--step") { Description = "Interval in seconds between sampled tiles.", DefaultValueFactory = static _ => 5.0 };
        var cols = new Option<int>("--cols") { Description = "Columns per sheet.", DefaultValueFactory = static _ => 4 };
        var rows = new Option<int>("--rows") { Description = "Rows per sheet.", DefaultValueFactory = static _ => 4 };
        var width = new Option<int>("--thumb-width") { Description = "Thumbnail width in pixels.", DefaultValueFactory = static _ => 320 };
        var json = new Option<bool>("--json") { Description = "Emit structured JSON output." };
        var cmd = new Command("sheet", "Generate grid contact sheets and a JSON tile manifest.");
        cmd.Arguments.Add(media);
        cmd.Options.Add(outDir);
        cmd.Options.Add(start);
        cmd.Options.Add(end);
        cmd.Options.Add(step);
        cmd.Options.Add(cols);
        cmd.Options.Add(rows);
        cmd.Options.Add(width);
        cmd.Options.Add(json);
        cmd.SetAction(parse =>
        {
            var result = VideoSheetGenerator.Generate(
                parse.GetRequiredValue(media),
                parse.GetRequiredValue(outDir),
                parse.GetValue(start),
                parse.GetValue(end),
                parse.GetValue(step),
                parse.GetValue(cols),
                parse.GetValue(rows),
                parse.GetValue(width));

            if (parse.GetValue(json))
                VideoInspectFormat.WriteJson(output, result);
            else output.WriteLine($"Generated {result.SheetCount} sheet(s) ({result.TileCount} tiles) -> {result.OutputDir}");
        });
        return cmd;
    }

    private static Command CreateScanCommand(TextWriter output)
    {
        var media = new Argument<string>("media") { Description = "Path to input media file." };
        var json = new Option<bool>("--json") { Description = "Emit structured JSON output." };
        var cmd = new Command("scan", "Scan video and audio streams for black frames, freezes, flashes, flicker, clipping, and silence.");
        cmd.Arguments.Add(media);
        cmd.Options.Add(json);
        cmd.SetAction(parse =>
        {
            var report = VideoAnomalyScanner.Scan(parse.GetRequiredValue(media));

            if (parse.GetValue(json))
                VideoInspectFormat.WriteJson(output, report);
            else VideoInspectFormat.WriteScan(output, report);
        });
        return cmd;
    }

    private static Command CreateDiffCommand(TextWriter output)
    {
        var mediaA = new Argument<string>("mediaA") { Description = "First media file." };
        var mediaB = new Argument<string>("mediaB") { Description = "Second media file." };
        var index = new Option<long?>("--index") { Description = "Target frame index." };
        var time = new Option<double?>("--time") { Description = "Target timestamp in seconds." };
        var outFile = new Option<string?>("--out") { Description = "Optional amplified pixel-diff heatmap PNG output path." };
        var json = new Option<bool>("--json") { Description = "Emit structured JSON output." };
        var cmd = new Command("diff", "Compare one frame across two media files pixel-by-pixel.");
        cmd.Arguments.Add(mediaA);
        cmd.Arguments.Add(mediaB);
        cmd.Options.Add(index);
        cmd.Options.Add(time);
        cmd.Options.Add(outFile);
        cmd.Options.Add(json);
        cmd.SetAction(parse =>
        {
            var diff = VideoFrameDiff.Compare(
                parse.GetRequiredValue(mediaA),
                parse.GetRequiredValue(mediaB),
                parse.GetValue(index),
                parse.GetValue(time),
                parse.GetValue(outFile));

            if (parse.GetValue(json))
                VideoInspectFormat.WriteJson(output, diff);
            else VideoInspectFormat.WriteDiff(output, diff);
        });
        return cmd;
    }

    private static Command CreateAudioCommand(TextWriter output)
    {
        var media = new Argument<string>("media") { Description = "Path to input media file." };
        var start = new Option<double>("--start") { Description = "Clip start time in seconds.", Required = true };
        var end = new Option<double>("--end") { Description = "Clip end time in seconds.", Required = true };
        var outFile = new Option<string>("--out") { Description = "Destination WAV path.", Required = true };
        var json = new Option<bool>("--json") { Description = "Emit structured JSON output." };
        var cmd = new Command("audio", "Extract an exact 16-bit PCM WAV slice from a media file.");
        cmd.Arguments.Add(media);
        cmd.Options.Add(start);
        cmd.Options.Add(end);
        cmd.Options.Add(outFile);
        cmd.Options.Add(json);
        cmd.SetAction(parse =>
        {
            var result = VideoFrameExtractor.ExtractAudio(
                parse.GetRequiredValue(media),
                parse.GetRequiredValue(outFile),
                parse.GetValue(start),
                parse.GetValue(end));

            if (parse.GetValue(json))
                VideoInspectFormat.WriteJson(output, result);
            else output.WriteLine($"Extracted {result.DurationSeconds:F2}s WAV ({result.SampleRate} Hz {result.Channels}ch) -> {result.OutputPath}");
        });
        return cmd;
    }

    private static Command CreateMarkersCommand(TextWriter output)
    {
        var media = new Argument<string>("media") { Description = "Path to media file or .events.jsonl sidecar." };
        var kind = new Option<string?>("--kind") { Description = "Optional event kind filter." };
        var filter = new Option<string?>("--filter") { Description = "Optional label substring filter." };
        var json = new Option<bool>("--json") { Description = "Emit structured JSON output." };
        var cmd = new Command("markers", "List and filter frame-indexed sidecar events for a recording.");
        cmd.Arguments.Add(media);
        cmd.Options.Add(kind);
        cmd.Options.Add(filter);
        cmd.Options.Add(json);
        cmd.SetAction(parse =>
        {
            var path = parse.GetRequiredValue(media);
            var events = path.EndsWith(".jsonl", StringComparison.OrdinalIgnoreCase)
                ? VideoTimelineReader.Read(path)
                : VideoTimelineReader.ReadForMedia(path);
            var kindFilter = parse.GetValue(kind);
            var textFilter = parse.GetValue(filter);
            var matched = new List<VideoTimelineEvent>();

            foreach (var entry in events)
            {
                if (!string.IsNullOrWhiteSpace(kindFilter) && !entry.Kind.Equals(kindFilter, StringComparison.OrdinalIgnoreCase))
                    continue;

                if (!string.IsNullOrWhiteSpace(textFilter) && !entry.Label.Contains(textFilter, StringComparison.OrdinalIgnoreCase))
                    continue;

                matched.Add(entry);
            }

            if (parse.GetValue(json))
                VideoInspectFormat.WriteJson(output, matched);
            else
            {
                foreach (var entry in matched)
                {
                    var suffix = entry.Data != null ? $" | {entry.Data}" : "";
                    output.WriteLine($"frame={entry.FrameIndex} pts={entry.PtsSeconds:F3}s [{entry.Kind}] {entry.Label}{suffix}");
                }
            }
        });
        return cmd;
    }
}
