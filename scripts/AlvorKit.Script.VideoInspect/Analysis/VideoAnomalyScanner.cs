namespace AlvorKit;

/// <summary>Scans decoded video and audio streams for black frames, freezes, flashes, flicker spikes, clipping, and silence.</summary>
internal static class VideoAnomalyScanner
{
    private const int SamplePixelStep = 16;

    /// <summary>Runs a full-stream QA scan over <paramref name="mediaPath"/> and correlates spans with sidecar markers.</summary>
    internal static VideoScanReport Scan(string mediaPath)
    {
        var markers = VideoTimelineReader.ReadForMedia(mediaPath);

        using var decoder = VideoFrameExtractor.OpenDecoder(mediaPath);
        var info = decoder.Info;
        var rgba = info.HasVideo ? new byte[info.RgbaByteCount] : [];
        var audio = info.HasAudio ? new float[Math.Max(4096, info.AudioSampleRate) * Math.Max(1, info.AudioChannels)] : [];
        var sampleCount = info.HasVideo ? (info.RgbaByteCount / (SamplePixelStep * 4)) + 1 : 1;
        var prevLuma = new byte[sampleCount];
        var state = new ScanState();
        var spans = new List<VideoAnomalySpan>();
        var bucketSq = new Dictionary<int, double>();
        var bucketCnt = new Dictionary<int, long>();

        while (true)
        {
            var read = decoder.ReadNext(rgba, audio);

            if (read.IsEndOfStream)
                break;

            if (read.IsAudio)
                ScanAudioChunk(audio, read.AudioFrames, info.AudioChannels, read.Timestamp.TotalSeconds, ref state, bucketSq, bucketCnt);
            else if (read.IsVideo)
                ScanVideoFrame(rgba, info.RgbaByteCount, read.Timestamp.TotalSeconds, prevLuma, markers, spans, ref state);
        }

        FlushRuns(state.LastVideoPts, markers, spans, ref state);
        var silentBuckets = CollectAudioSilence(bucketSq, bucketCnt, markers, spans);
        var videoDuration = info.FrameRate > 0 ? state.VideoFrames / info.FrameRate : state.LastVideoPts;
        var audioDuration = info.AudioSampleRate > 0 ? (double)state.AudioFrames / info.AudioSampleRate : 0.0;
        var rms = state.AudioSamples > 0 ? Math.Sqrt(state.AudioSumSq / state.AudioSamples) : 0.0;
        var rmsDb = rms > 1e-6 ? 20.0 * Math.Log10(rms) : -120.0;

        return new(
            Path.GetFullPath(mediaPath),
            state.VideoFrames,
            videoDuration,
            state.AudioFrames,
            audioDuration,
            info.HasAudio ? audioDuration - videoDuration : 0.0,
            state.BlackFrames,
            state.NearBlackFrames,
            state.FlashFrames,
            state.DuplicateFrames,
            state.FlickerSpikes,
            state.ClippedAudioSamples,
            Math.Round(state.PeakAudio, 4),
            Math.Round(rmsDb, 2),
            silentBuckets,
            [.. spans]);
    }

    private static void ScanVideoFrame(
        byte[] rgba,
        int byteCount,
        double pts,
        byte[] prevLuma,
        List<VideoTimelineEvent> markers,
        List<VideoAnomalySpan> spans,
        ref ScanState state)
    {
        var lumaSum = 0L;
        var diffSum = 0L;
        var samples = 0;
        var stride = SamplePixelStep * 4;

        for (var i = 0; i < byteCount; i += stride)
        {
            var y = (rgba[i] * 77 + rgba[i + 1] * 150 + rgba[i + 2] * 29) >> 8;
            lumaSum += y;

            if (state.HasPrevVideo)
                diffSum += Math.Abs(y - prevLuma[samples]);

            prevLuma[samples++] = (byte)y;
        }

        var avgLuma = lumaSum / (double)Math.Max(1, samples);
        var avgDiff = state.HasPrevVideo ? diffSum / (double)Math.Max(1, samples) : 0.0;
        state.HasPrevVideo = true;
        state.LastVideoPts = pts;
        state.VideoFrames++;

        if (avgLuma < 2.0)
            state.BlackFrames++;

        if (avgLuma < 8.0)
        {
            state.NearBlackFrames++;

            if (state.BlackRun == 0)
                state.BlackStart = pts;

            state.BlackRun++;
        }
        else
        {
            if (state.BlackRun >= 15)
                spans.Add(new("black", state.BlackStart, pts, state.BlackRun, VideoFrameExtractor.NearestMarker(markers, state.BlackStart)));

            state.BlackRun = 0;
        }

        if (avgLuma > 235.0)
            state.FlashFrames++;

        if (state.VideoFrames > 1 && avgDiff < 0.08)
        {
            state.DuplicateFrames++;

            if (state.FreezeRun == 0)
                state.FreezeStart = pts;

            state.FreezeRun++;
        }
        else
        {
            if (state.FreezeRun >= 90)
                spans.Add(new("freeze", state.FreezeStart, pts, state.FreezeRun, VideoFrameExtractor.NearestMarker(markers, state.FreezeStart)));

            state.FreezeRun = 0;
        }

        if (state.VideoFrames > 2 && state.PrevAvgDiff > 40.0 && avgDiff > 40.0)
            state.FlickerSpikes++;

        state.PrevAvgDiff = avgDiff;
    }

    private static void ScanAudioChunk(
        float[] audio,
        int audioFrames,
        int channels,
        double pts,
        ref ScanState state,
        Dictionary<int, double> bucketSq,
        Dictionary<int, long> bucketCnt)
    {
        var sampleCount = audioFrames * channels;
        var sumSq = 0.0;

        for (var i = 0; i < sampleCount; i++)
        {
            var s = audio[i];
            var abs = MathF.Abs(s);

            if (abs >= 0.999f)
                state.ClippedAudioSamples++;

            if (abs > state.PeakAudio)
                state.PeakAudio = abs;

            sumSq += s * s;
        }

        state.AudioFrames += audioFrames;
        state.AudioSamples += sampleCount;
        state.AudioSumSq += sumSq;

        var bucket = (int)(pts / 5.0);
        bucketSq[bucket] = bucketSq.GetValueOrDefault(bucket) + sumSq;
        bucketCnt[bucket] = bucketCnt.GetValueOrDefault(bucket) + sampleCount;
    }

    private static void FlushRuns(double endPts, List<VideoTimelineEvent> markers, List<VideoAnomalySpan> spans, ref ScanState state)
    {
        if (state.BlackRun >= 15)
            spans.Add(new("black", state.BlackStart, endPts, state.BlackRun, VideoFrameExtractor.NearestMarker(markers, state.BlackStart)));

        if (state.FreezeRun >= 90)
            spans.Add(new("freeze", state.FreezeStart, endPts, state.FreezeRun, VideoFrameExtractor.NearestMarker(markers, state.FreezeStart)));
    }

    private static int CollectAudioSilence(
        Dictionary<int, double> bucketSq,
        Dictionary<int, long> bucketCnt,
        List<VideoTimelineEvent> markers,
        List<VideoAnomalySpan> spans)
    {
        if (bucketCnt.Count == 0)
            return 0;

        var maxBucket = 0;

        foreach (var key in bucketCnt.Keys)
        {
            if (key > maxBucket)
                maxBucket = key;
        }

        var silentCount = 0;
        var runStart = -1;

        for (var b = 0; b <= maxBucket; b++)
        {
            var cnt = bucketCnt.GetValueOrDefault(b);
            var rms = cnt > 0 ? Math.Sqrt(bucketSq.GetValueOrDefault(b) / cnt) : 0.0;
            var db = rms > 1e-6 ? 20.0 * Math.Log10(rms) : -120.0;

            if (db < -60.0)
            {
                silentCount++;

                if (runStart < 0)
                    runStart = b;
            }
            else
            {
                if (runStart >= 0 && b - runStart >= 2)
                    spans.Add(new("silence", runStart * 5.0, b * 5.0, b - runStart, VideoFrameExtractor.NearestMarker(markers, runStart * 5.0)));

                runStart = -1;
            }
        }

        if (runStart >= 0 && maxBucket + 1 - runStart >= 2)
            spans.Add(new("silence", runStart * 5.0, (maxBucket + 1) * 5.0, maxBucket + 1 - runStart, VideoFrameExtractor.NearestMarker(markers, runStart * 5.0)));

        return silentCount;
    }

    private struct ScanState
    {
        public long VideoFrames, AudioFrames, AudioSamples;
        public double AudioSumSq, LastVideoPts, PrevAvgDiff, BlackStart, FreezeStart;
        public long BlackFrames, NearBlackFrames, FlashFrames, DuplicateFrames, FlickerSpikes, ClippedAudioSamples;
        public long BlackRun, FreezeRun;
        public float PeakAudio;
        public bool HasPrevVideo;
    }
}
