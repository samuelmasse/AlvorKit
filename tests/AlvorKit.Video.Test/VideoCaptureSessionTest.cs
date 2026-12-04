namespace AlvorKit;

[TestClass]
public class VideoCaptureSessionTest
{
    /// <summary>Verifies VideoProfile factories pick expected codecs, extensions, and scaled review bitrates.</summary>
    [TestMethod]
    public void VideoEncodeOptions_ForProfile_SelectsExpectedCodecsAndBitrates()
    {
        var size = new Vec2i(1280, 720);
        var review = VideoEncodeOptions.ForProfile(VideoProfile.Review, size, 30, 44100, 2);
        var lossless = VideoEncodeOptions.ForProfile(VideoProfile.Lossless, size, 30, 44100, 2);
        var gif = VideoEncodeOptions.ForProfile(VideoProfile.Gif, size, 15, 44100, 2);

        Assert.AreEqual(".mp4", VideoEncodeOptions.DefaultExtension(VideoProfile.Review));
        Assert.AreEqual(".mkv", VideoEncodeOptions.DefaultExtension(VideoProfile.Lossless));
        Assert.AreEqual(".gif", VideoEncodeOptions.DefaultExtension(VideoProfile.Gif));
        Assert.AreEqual(FfmpegVideoCodec.VideoCodecAuto, review.VideoCodec);
        Assert.AreEqual(FfmpegAudioCodec.AudioCodecAac, review.Audio.Codec);
        Assert.IsTrue(review.VideoBitrate >= 20_000_000, $"Expected >=20 Mbps review bitrate at 720p, got {review.VideoBitrate}.");
        Assert.AreEqual(FfmpegVideoCodec.VideoCodecFfv1, lossless.VideoCodec);
        Assert.AreEqual(FfmpegAudioCodec.AudioCodecPcmS16le, lossless.Audio.Codec);
        Assert.AreEqual(FfmpegVideoCodec.VideoCodecGif, gif.VideoCodec);
        Assert.IsFalse(gif.Audio.Enabled);

        var mp4Only = VideoEncodeOptions.Mp4(size, 30, 8_000_000);
        var hevc = VideoEncodeOptions.Hevc(size, 30, 12_000_000);
        var hevcAudio = VideoEncodeOptions.HevcWithAudio(size, 30, 12_000_000, 44100, 2);
        var losslessOnly = VideoEncodeOptions.ForProfile(VideoProfile.Lossless, size, 30);
        var gifOnly = VideoEncodeOptions.ForProfile(VideoProfile.Gif, size, 15);
        var reviewOnly = VideoEncodeOptions.ForProfile(VideoProfile.Review, size, 30);
        Assert.AreEqual(FfmpegVideoCodec.VideoCodecAuto, mp4Only.VideoCodec);
        Assert.AreEqual(FfmpegVideoCodec.VideoCodecHevc, hevc.VideoCodec);
        Assert.IsTrue(hevcAudio.Audio.Enabled);
        Assert.IsFalse(losslessOnly.Audio.Enabled);
        Assert.AreEqual(FfmpegVideoCodec.VideoCodecGif, gifOnly.VideoCodec);
        Assert.IsFalse(reviewOnly.Audio.Enabled);
    }

    /// <summary>Verifies VideoCaptureSession stride ticks, guard rails, and timeline reader/writer edge cases.</summary>
    [TestMethod]
    public void VideoCaptureSession_StrideAndTimelineGuards_WorkCleanly()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"alvorkit-session-guard-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "stride.mkv");
        var timelinePath = VideoTimelineReader.SidecarPath(path);

        try
        {
            Assert.AreEqual(0, VideoTimelineReader.Read("").Count);
            Assert.AreEqual(0, VideoTimelineReader.Read(timelinePath).Count);
            Assert.ThrowsException<ArgumentException>(() => new VideoTimelineWriter(""));

            using (var writer = new VideoTimelineWriter(timelinePath))
            {
                writer.Record(new(0, 0.0, 0, 0.0, "mark", "first", null));
                writer.Flush();
                writer.Dispose();
                writer.Record(new(1, 0.1, 1, 0.1, "mark", "ignored", null));
                writer.Dispose();
            }

            File.AppendAllText(timelinePath, "\n   \n");
            Assert.AreEqual(1, VideoTimelineReader.Read(timelinePath).Count);

            var size = new Vec2i(64, 48);
            var rgba = CreateGradientFrame(size);
            using var session = new VideoCaptureSession(new FfmpegBackend());
            Assert.AreEqual(0, session.AdvanceClock(0.1, () => { }));
            session.Mark("mark", "ignored_when_closed", 0, 0.0);
            Assert.ThrowsException<InvalidDataException>(() => session.Open(dir, VideoEncodeOptions.ForProfile(VideoProfile.Lossless, size, 30)));
            Assert.ThrowsException<InvalidDataException>(() => session.Finish());

            session.Open(path, VideoEncodeOptions.ForProfile(VideoProfile.Lossless, size, 30));
            Assert.ThrowsException<ArgumentOutOfRangeException>(() => session.SetStrideTicks(0));
            session.SetStrideTicks(3);
            Assert.AreEqual(0, session.AdvanceClock(0.0, () => { }));
            Assert.AreEqual(0, session.AdvanceClock(0.016, () => session.WriteFrame(rgba)));
            Assert.AreEqual(0, session.AdvanceClock(0.016, () => session.WriteFrame(rgba)));
            Assert.AreEqual(1, session.AdvanceClock(0.016, () => session.WriteFrame(rgba)));
            session.Mark("tick", "captured", 3, 0.048);
            Assert.AreEqual(1, session.VideoFrames);
            Assert.AreEqual(0, session.AudioFrames);
            Assert.AreEqual(1, session.MarkerCount);

            var summary = session.Finish();
            Assert.AreEqual(timelinePath, summary.TimelinePath);
            Assert.AreEqual(1, summary.VideoFrames);
            Assert.AreEqual(1, summary.MarkerCount);
        }
        finally
        {
            if (Directory.Exists(dir))
                Directory.Delete(dir, true);
        }
    }

    /// <summary>Verifies VideoCaptureSession locks frame cadence to audio via IOfflineAudioSinkHost and writes JSONL markers.</summary>
    [TestMethod]
    public void VideoCaptureSession_LosslessWithOfflineSinkHost_SyncsAudioAndWritesTimeline()
    {
        var path = Path.Combine(Path.GetTempPath(), $"alvorkit-session-{Guid.NewGuid():N}.mkv");
        var timelinePath = VideoTimelineReader.SidecarPath(path);

        try
        {
            var size = new Vec2i(128, 96);
            var ma = new HostedSilentMa(new MaBackend());
            var rgba = CreateGradientFrame(size);

            VideoCaptureSummary summary;

            using (var session = new VideoCaptureSession(new FfmpegBackend()))
            using (var mixer = new AudioMixer(ma))
            {
                mixer.Open();
                session.Open(path, VideoEncodeOptions.ForProfile(VideoProfile.Lossless, size, 30, 44100, 2));
                ma.OfflineSink = session.AudioSink;

                using var voice = mixer.CreateVoice();
                voice.Play(OpenTone, AudioPlayOptions.OneShot(0.5f, 44100));

                for (var tick = 0; tick < 60; tick++)
                {
                    if (tick == 10)
                        session.Mark("milestone", "intro_start", tick, tick / 60.0);

                    if (tick == 40)
                        session.Mark("death", "bsp6_door", tick, tick / 60.0, "hp=0");

                    mixer.Advance(1.0 / 60.0);
                    session.AdvanceClock(1.0 / 60.0, () => session.WriteFrame(rgba));
                }

                ma.OfflineSink = null;
                summary = session.Finish();
            }

            Assert.AreEqual(30, summary.VideoFrames);
            Assert.IsTrue(summary.AudioFrames >= 44000 && summary.AudioFrames <= 44200,
                $"Expected ~44100 audio frames, got {summary.AudioFrames}.");
            Assert.IsTrue(Math.Abs(summary.AvDeltaSeconds) < 0.01,
                $"Expected <10ms A/V delta, got {summary.AvDeltaSeconds:F4}s.");
            Assert.AreEqual(2, summary.MarkerCount);
            Assert.IsNull(summary.Failure);

            var events = VideoTimelineReader.ReadForMedia(path);
            Assert.AreEqual(2, events.Count);
            Assert.AreEqual("milestone", events[0].Kind);
            Assert.AreEqual("intro_start", events[0].Label);
            Assert.AreEqual(5, events[0].FrameIndex);
            Assert.AreEqual("death", events[1].Kind);
            Assert.AreEqual("hp=0", events[1].Data);
            Assert.AreEqual(20, events[1].FrameIndex);
        }
        finally
        {
            if (File.Exists(path))
                File.Delete(path);

            if (File.Exists(timelinePath))
                File.Delete(timelinePath);
        }
    }

    private static byte[] CreateGradientFrame(Vec2i size)
    {
        var rgba = new byte[size.X * size.Y * 4];

        for (var y = 0; y < size.Y; y++)
        {
            for (var x = 0; x < size.X; x++)
            {
                var idx = (y * size.X + x) * 4;
                rgba[idx] = (byte)(x * 2 % 256);
                rgba[idx + 1] = (byte)(y * 2 % 256);
                rgba[idx + 2] = 180;
                rgba[idx + 3] = 255;
            }
        }

        return rgba;
    }

    private static bool OpenTone([NotNullWhen(true)] out IPcmStream? stream, out string error)
    {
        stream = new ToneStream(44100, 2, 44100);
        error = "";
        return true;
    }

    private unsafe class HostedSilentMa(Ma inner) : MaWrapper(inner), IOfflineAudioSinkHost
    {
        private IPcmAudioSink? offlineSink;

        public IPcmAudioSink? OfflineSink
        {
            get => offlineSink;
            set => offlineSink = value;
        }

        public override MaResult EngineInit(MaEngineConfig* pConfig, MaEngine* pEngine)
        {
            var config = pConfig == null ? Inner.EngineConfigInit() : *pConfig;
            config.PDevice = null;
            config.NoDevice = 1;
            return Inner.EngineInit(&config, pEngine);
        }
    }

    private class ToneStream : IPcmStream
    {
        private readonly byte[] bytes;
        private long position;

        public long Length => bytes.Length;

        public long Position
        {
            get => position;
            set => position = value;
        }

        public ToneStream(int rate, int channels, int frames)
        {
            var dataBytes = frames * channels * sizeof(short);
            bytes = new byte[44 + dataBytes];
            Encoding.ASCII.GetBytes("RIFF").CopyTo(bytes, 0);
            BitConverter.TryWriteBytes(bytes.AsSpan(4, 4), (uint)(36 + dataBytes));
            Encoding.ASCII.GetBytes("WAVEfmt ").CopyTo(bytes, 8);
            BitConverter.TryWriteBytes(bytes.AsSpan(16, 4), 16u);
            BitConverter.TryWriteBytes(bytes.AsSpan(20, 2), (ushort)1);
            BitConverter.TryWriteBytes(bytes.AsSpan(22, 2), (ushort)channels);
            BitConverter.TryWriteBytes(bytes.AsSpan(24, 4), (uint)rate);
            BitConverter.TryWriteBytes(bytes.AsSpan(28, 4), (uint)(rate * channels * sizeof(short)));
            BitConverter.TryWriteBytes(bytes.AsSpan(32, 2), (ushort)(channels * sizeof(short)));
            BitConverter.TryWriteBytes(bytes.AsSpan(34, 2), (ushort)16);
            Encoding.ASCII.GetBytes("data").CopyTo(bytes, 36);
            BitConverter.TryWriteBytes(bytes.AsSpan(40, 4), (uint)dataBytes);

            var samples = MemoryMarshal.Cast<byte, short>(bytes.AsSpan(44));

            for (var frame = 0; frame < frames; frame++)
            {
                var sample = (short)(MathF.Sin(float.Tau * 440f * frame / rate) * 16000f);

                for (var ch = 0; ch < channels; ch++)
                    samples[(frame * channels) + ch] = sample;
            }
        }

        public bool TryRead(Span<byte> output, out int read, out string error)
        {
            var available = (int)Math.Min(output.Length, bytes.Length - position);

            if (available > 0)
            {
                bytes.AsSpan((int)position, available).CopyTo(output);
                position += available;
            }

            read = available;
            error = "";
            return true;
        }

        public void Dispose() { }
    }
}
