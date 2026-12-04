namespace AlvorKit;

/// <summary>Extracts stream metadata, pixel-exact PNG frames, and WAV audio slices using <see cref="VideoDecoder"/>.</summary>
internal static class VideoFrameExtractor
{
    /// <summary>Decodes the media streams to measure exact frame counts, A/V sync delta, and sidecar marker count.</summary>
    internal static VideoInspectInfo ReadInfo(string mediaPath)
    {
        using var decoder = OpenDecoder(mediaPath);
        var info = decoder.Info;
        var audioBuffer = info.HasAudio ? new float[Math.Max(4096, info.AudioSampleRate) * Math.Max(1, info.AudioChannels)] : [];
        var videoFrames = 0L;
        var audioFrames = 0L;

        while (true)
        {
            var result = decoder.ReadNext([], audioBuffer);

            if (result.IsEndOfStream)
                break;

            if (result.IsVideo)
                videoFrames++;
            else if (result.IsAudio)
                audioFrames += result.AudioFrames;
        }

        var videoDuration = info.FrameRate > 0 ? videoFrames / info.FrameRate : info.Duration.TotalSeconds;
        var audioDuration = info.AudioSampleRate > 0 ? (double)audioFrames / info.AudioSampleRate : 0.0;
        var timelinePath = VideoTimelineReader.SidecarPath(mediaPath);
        var markers = VideoTimelineReader.Read(timelinePath);
        return new(
            Path.GetFullPath(mediaPath),
            info.Size.X,
            info.Size.Y,
            info.FrameRate,
            info.Duration.TotalSeconds,
            videoFrames,
            videoDuration,
            info.HasAudio,
            info.AudioSampleRate,
            info.AudioChannels,
            audioFrames,
            audioDuration,
            info.HasAudio ? audioDuration - videoDuration : 0.0,
            File.Exists(timelinePath) ? Path.GetFullPath(timelinePath) : "",
            markers.Count);
    }

    /// <summary>Extracts one pixel-exact PNG frame by index, timestamp, or sidecar marker label, with optional crop.</summary>
    internal static VideoFrameExtractResult ExtractFrame(
        string mediaPath,
        string outputPath,
        long? frameIndex,
        double? timeSeconds,
        string? markerQuery,
        VideoCropRect? crop)
    {
        var (targetIndex, targetTime, matchedMarker) = ResolveTarget(mediaPath, frameIndex, timeSeconds, markerQuery);
        var (size, rgba, actualIndex, pts) = DecodeSingleFrame(mediaPath, targetIndex, targetTime);
        var outSize = size;
        var outPixels = rgba;

        if (crop.HasValue)
        {
            outPixels = RgbaPngWriter.Crop(rgba, size, crop.Value.Origin, crop.Value.Size);
            outSize = crop.Value.Size;
        }

        var fullOut = Path.GetFullPath(outputPath);
        RgbaPngWriter.WriteFile(fullOut, outSize, outPixels);
        return new(Path.GetFullPath(mediaPath), fullOut, actualIndex, pts, outSize.X, outSize.Y, matchedMarker);
    }

    /// <summary>Extracts an exact PCM WAV audio clip covering <paramref name="startSeconds"/>..<paramref name="endSeconds"/>.</summary>
    internal static VideoAudioExtractResult ExtractAudio(
        string mediaPath,
        string outputPath,
        double startSeconds,
        double endSeconds)
    {
        if (endSeconds <= startSeconds)
            throw new ArgumentOutOfRangeException(nameof(endSeconds), "Audio end time must exceed start time.");

        using var decoder = OpenDecoder(mediaPath);
        var info = decoder.Info;

        if (!info.HasAudio)
            throw new InvalidDataException("Media file has no audio stream.");

        var chunk = new float[Math.Max(4096, info.AudioSampleRate) * info.AudioChannels];
        var collected = new List<float>();
        var frameCursor = 0L;
        var startFrame = (long)Math.Floor(Math.Max(0.0, startSeconds) * info.AudioSampleRate);
        var endFrame = (long)Math.Ceiling(endSeconds * info.AudioSampleRate);

        while (frameCursor < endFrame)
        {
            var read = decoder.ReadNext([], chunk);

            if (read.IsEndOfStream)
                break;

            if (!read.IsAudio)
                continue;

            var chunkEnd = frameCursor + read.AudioFrames;

            if (chunkEnd > startFrame)
            {
                var localStart = (int)Math.Max(0, startFrame - frameCursor);
                var localEnd = (int)Math.Min(read.AudioFrames, endFrame - frameCursor);
                var sampleStart = localStart * info.AudioChannels;
                var sampleCount = (localEnd - localStart) * info.AudioChannels;

                for (var i = 0; i < sampleCount; i++)
                    collected.Add(chunk[sampleStart + i]);
            }

            frameCursor = chunkEnd;
        }

        var fullOut = Path.GetFullPath(outputPath);
        var writtenFrames = collected.Count / info.AudioChannels;
        PcmWavWriter.WriteFile(fullOut, info.AudioSampleRate, info.AudioChannels, CollectionsMarshal.AsSpan(collected));
        return new(
            Path.GetFullPath(mediaPath),
            fullOut,
            startSeconds,
            endSeconds,
            info.AudioSampleRate,
            info.AudioChannels,
            writtenFrames,
            (double)writtenFrames / info.AudioSampleRate);
    }

    /// <summary>Opens a <see cref="VideoDecoder"/> backed by the native FFmpeg backend.</summary>
    internal static VideoDecoder OpenDecoder(string mediaPath)
    {
        var decoder = new VideoDecoder(new FfmpegBackend());
        decoder.Open(mediaPath);
        return decoder;
    }

    /// <summary>Finds the most recent sidecar marker at or before <paramref name="ptsSeconds"/>.</summary>
    internal static string? NearestMarker(List<VideoTimelineEvent> markers, double ptsSeconds)
    {
        string? best = null;

        foreach (var marker in markers)
        {
            if (marker.PtsSeconds <= ptsSeconds + 0.05)
                best = marker.Label;
            else break;
        }

        return best;
    }

    /// <summary>Seeks and decodes one RGBA8 video frame matching <paramref name="frameIndex"/> or <paramref name="timeSeconds"/>.</summary>
    internal static (Vec2i Size, byte[] Rgba, long FrameIndex, double PtsSeconds) DecodeSingleFrame(
        string mediaPath,
        long? frameIndex,
        double? timeSeconds)
    {
        using var decoder = OpenDecoder(mediaPath);
        var info = decoder.Info;

        if (!info.HasVideo)
            throw new InvalidDataException("Media file has no video stream.");

        var rgba = new byte[info.RgbaByteCount];
        var targetTime = timeSeconds ?? (frameIndex.HasValue && info.FrameRate > 0 ? frameIndex.Value / info.FrameRate : 0.0);

        if (targetTime > 0.5)
            decoder.Seek(TimeSpan.FromSeconds(Math.Max(0.0, targetTime - 0.1)));

        var targetIndex = frameIndex ?? (info.FrameRate > 0 ? (long)Math.Round(targetTime * info.FrameRate) : 0L);
        var decoded = false;
        var lastPts = 0.0;
        var lastIndex = 0L;

        while (true)
        {
            var read = decoder.ReadNext(rgba, []);

            if (read.IsEndOfStream)
                break;

            if (!read.IsVideo)
                continue;

            decoded = true;
            lastPts = read.Timestamp.TotalSeconds;
            lastIndex = info.FrameRate > 0 ? (long)Math.Round(lastPts * info.FrameRate) : lastIndex + 1;

            if (frameIndex.HasValue ? lastIndex >= targetIndex : lastPts >= targetTime - 0.005)
                return (info.Size, rgba, lastIndex, lastPts);
        }

        if (!decoded)
            throw new InvalidDataException("Could not decode any video frame from media file.");

        return (info.Size, rgba, lastIndex, lastPts);
    }

    private static (long? Index, double? Time, string? MatchedMarker) ResolveTarget(
        string mediaPath,
        long? frameIndex,
        double? timeSeconds,
        string? markerQuery)
    {
        if (string.IsNullOrWhiteSpace(markerQuery))
            return (frameIndex, timeSeconds, null);

        var markers = VideoTimelineReader.ReadForMedia(mediaPath);

        foreach (var marker in markers)
        {
            if (marker.Label.Contains(markerQuery, StringComparison.OrdinalIgnoreCase))
                return (marker.FrameIndex, null, marker.Label);
        }

        throw new KeyNotFoundException($"No sidecar marker matching '{markerQuery}' found for '{mediaPath}'.");
    }
}
