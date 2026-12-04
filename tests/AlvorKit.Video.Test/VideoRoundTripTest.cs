namespace AlvorKit;

[TestClass]
public class VideoRoundTripTest
{
    /// <summary>MP4 encoding with FlipVertical and AudioMixer offline sink round-trips upright video and audio.</summary>
    [TestMethod]
    public void VideoEncoder_Mp4WithAudioMixer_RoundTripsVideoOrientationAndAudio()
    {
        var path = CreateTempMediaPath(".mp4");

        try
        {
            var size = new Vec2i(160, 120);
            var options = VideoEncodeOptions.Mp4WithAudio(size, 30, 44100, 2) with { FlipVertical = true };

            using (var encoder = new VideoEncoder(new FfmpegBackend()))
            using (var mixer = new AudioMixer(new OfflineMa(new MaBackend())))
            {
                mixer.Open();
                encoder.Open(path, options);
                mixer.SetOfflineSink(encoder);

                using var voice = mixer.CreateVoice();
                voice.Play(OpenSineWave, AudioPlayOptions.OneShot(0.8f, 44100));

                var frame = CreateBottomUpRedTopBlueBottom(size);

                for (var i = 0; i < 30; i++)
                {
                    encoder.WriteVideoFrame(frame);
                    mixer.Advance(1.0 / 30.0);
                }

                mixer.SetOfflineSink(null);
                encoder.Finish();
                Assert.AreEqual(30, encoder.FramesWritten);
                Assert.IsNull(encoder.Failure);
            }

            Assert.IsTrue(File.Exists(path), "Expected output MP4 file to exist.");
            Assert.IsTrue(new FileInfo(path).Length > 1000, "Expected non-trivial MP4 file size.");

            using var decoder = new VideoDecoder(new FfmpegBackend());
            decoder.Open(path);

            Assert.IsTrue(decoder.Info.HasVideo);
            Assert.IsTrue(decoder.Info.HasAudio);
            Assert.AreEqual(size, decoder.Info.Size);
            Assert.AreEqual(44100, decoder.Info.AudioSampleRate);
            Assert.AreEqual(2, decoder.Info.AudioChannels);

            var rgba = new byte[decoder.Info.RgbaByteCount];
            var pcm = new float[4096 * decoder.Info.AudioChannels];
            var videoFrames = 0;
            var audioFrames = 0;
            var audioPeak = 0f;
            var checkedColors = false;

            while (true)
            {
                var result = decoder.ReadNext(rgba, pcm);

                if (result.IsEndOfStream)
                    break;

                if (result.IsVideo)
                {
                    videoFrames++;

                    if (!checkedColors)
                    {
                        var topOffset = (20 * size.X + 80) * 4;
                        var bottomOffset = (100 * size.X + 80) * 4;
                        Assert.IsTrue(rgba[topOffset] > 180 && rgba[topOffset + 2] < 80,
                            $"Expected red top pixel after vertical flip, got ({rgba[topOffset]},{rgba[topOffset + 1]},{rgba[topOffset + 2]}).");
                        Assert.IsTrue(rgba[bottomOffset + 2] > 180 && rgba[bottomOffset] < 80,
                            $"Expected blue bottom pixel after vertical flip, got ({rgba[bottomOffset]},{rgba[bottomOffset + 1]},{rgba[bottomOffset + 2]}).");
                        checkedColors = true;
                    }
                }
                else if (result.IsAudio)
                {
                    audioFrames += result.AudioFrames;
                    var sampleCount = result.AudioFrames * decoder.Info.AudioChannels;

                    for (var i = 0; i < sampleCount; i++)
                        audioPeak = Math.Max(audioPeak, MathF.Abs(pcm[i]));
                }
            }

            Assert.IsTrue(videoFrames >= 28, $"Expected ~30 decoded video frames, got {videoFrames}.");
            Assert.IsTrue(checkedColors, "Expected to decode at least one video frame.");
            Assert.IsTrue(audioFrames >= 35000, $"Expected ~44100 decoded audio frames, got {audioFrames}.");
            Assert.IsTrue(audioPeak > 0.2f, $"Expected non-silent decoded AAC audio, got peak {audioPeak}.");

            decoder.Seek(TimeSpan.Zero);
            var sawVideoAfterSeek = false;

            for (var i = 0; i < 64; i++)
            {
                var afterSeek = decoder.ReadNext(rgba, pcm);

                if (afterSeek.IsVideo)
                {
                    sawVideoAfterSeek = true;
                    break;
                }

                if (afterSeek.IsEndOfStream)
                    break;
            }

            Assert.IsTrue(sawVideoAfterSeek, "Expected to decode a video frame after seeking to zero.");
        }
        finally
        {
            TryDelete(path);
        }
    }

    /// <summary>Top-down video-only MP4 encoding preserves row orientation without creating an audio stream.</summary>
    [TestMethod]
    public void VideoEncoder_TopDownMp4WithoutAudio_PreservesTopDownColors()
    {
        var path = CreateTempMediaPath(".mp4");

        try
        {
            var size = new Vec2i(128, 96);

            using (var encoder = new VideoEncoder(new FfmpegBackend()))
            {
                encoder.Open(path, VideoEncodeOptions.Mp4(size, 30));
                var frame = CreateTopDownGreenTopYellowBottom(size);

                for (var i = 0; i < 12; i++)
                    encoder.WriteVideoFrame(frame);

                encoder.Finish();
            }

            using var decoder = new VideoDecoder(new FfmpegBackend());
            decoder.Open(path);

            Assert.IsTrue(decoder.Info.HasVideo);
            Assert.IsFalse(decoder.Info.HasAudio);
            Assert.AreEqual(size, decoder.Info.Size);

            var rgba = new byte[decoder.Info.RgbaByteCount];
            var result = decoder.ReadNext(rgba, []);
            Assert.IsTrue(result.IsVideo);

            var topOffset = (16 * size.X + 64) * 4;
            var bottomOffset = (80 * size.X + 64) * 4;
            Assert.IsTrue(rgba[topOffset + 1] > 180 && rgba[topOffset] < 80,
                $"Expected green top pixel, got ({rgba[topOffset]},{rgba[topOffset + 1]},{rgba[topOffset + 2]}).");
            Assert.IsTrue(rgba[bottomOffset] > 180 && rgba[bottomOffset + 1] > 180 && rgba[bottomOffset + 2] < 80,
                $"Expected yellow bottom pixel, got ({rgba[bottomOffset]},{rgba[bottomOffset + 1]},{rgba[bottomOffset + 2]}).");
        }
        finally
        {
            TryDelete(path);
        }
    }

    /// <summary>Animated GIF encoding and decoding round-trips multiple frames.</summary>
    [TestMethod]
    public void VideoEncoder_Gif_RoundTripsAnimatedFrames()
    {
        var path = CreateTempMediaPath(".gif");

        try
        {
            var size = new Vec2i(64, 64);

            using (var encoder = new VideoEncoder(new FfmpegBackend()))
            {
                encoder.Open(path, VideoEncodeOptions.Gif(size, 10));
                var frame = new byte[size.X * size.Y * 4];

                for (var i = 0; i < 6; i++)
                {
                    FillSolid(frame, (byte)(40 + i * 35), 100, (byte)(220 - i * 30));
                    encoder.WriteVideoFrame(frame);
                }

                encoder.Finish();
            }

            using var decoder = new VideoDecoder(new FfmpegBackend());
            decoder.Open(path);

            Assert.IsTrue(decoder.Info.HasVideo);
            Assert.IsFalse(decoder.Info.HasAudio);
            Assert.AreEqual(size, decoder.Info.Size);

            var rgba = new byte[decoder.Info.RgbaByteCount];
            var frames = 0;

            while (true)
            {
                var read = decoder.ReadNext(rgba, []);

                if (read.IsEndOfStream)
                    break;

                if (read.IsVideo)
                    frames++;
            }

            Assert.IsTrue(frames >= 4, $"Expected animated GIF frames, got {frames}.");
        }
        finally
        {
            TryDelete(path);
        }
    }

    /// <summary>Lossless FFV1 + PCM MKV encoding round-trips exact RGB pixel values and uncompressed audio.</summary>
    [TestMethod]
    public void VideoEncoder_MkvLosslessWithAudio_RoundTripsBitExactRgbAndPcm()
    {
        var path = CreateTempMediaPath(".mkv");

        try
        {
            var size = new Vec2i(128, 96);
            var videoOnly = VideoEncodeOptions.MkvLossless(size, 30);
            Assert.AreEqual(FfmpegVideoCodec.VideoCodecFfv1, videoOnly.VideoCodec);
            Assert.AreEqual(VideoAudioOptions.None, videoOnly.Audio);

            var options = VideoEncodeOptions.MkvLosslessWithAudio(size, 30, 44100, 2);
            var frame = CreateTopDownGreenTopYellowBottom(size);

            using (var encoder = new VideoEncoder(new FfmpegBackend()))
            using (var mixer = new AudioMixer(new OfflineMa(new MaBackend())))
            {
                mixer.Open();
                encoder.Open(path, options);
                mixer.SetOfflineSink(encoder);

                using var voice = mixer.CreateVoice();
                voice.Play(OpenSineWave, AudioPlayOptions.OneShot(0.8f, 44100));

                for (var i = 0; i < 12; i++)
                {
                    encoder.WriteVideoFrame(frame);
                    mixer.Advance(1.0 / 30.0);
                }

                mixer.SetOfflineSink(null);
                encoder.Finish();
                Assert.AreEqual(12, encoder.FramesWritten);
                Assert.IsNull(encoder.Failure);
            }

            using var decoder = new VideoDecoder(new FfmpegBackend());
            decoder.Open(path);

            Assert.IsTrue(decoder.Info.HasVideo);
            Assert.IsTrue(decoder.Info.HasAudio);
            Assert.AreEqual(size, decoder.Info.Size);
            Assert.AreEqual(44100, decoder.Info.AudioSampleRate);
            Assert.AreEqual(2, decoder.Info.AudioChannels);

            var rgba = new byte[decoder.Info.RgbaByteCount];
            var pcm = new float[4096 * decoder.Info.AudioChannels];
            var videoFrames = 0;
            var audioFrames = 0;
            var audioPeak = 0f;
            var checkedExact = false;

            while (true)
            {
                var result = decoder.ReadNext(rgba, pcm);

                if (result.IsEndOfStream)
                    break;

                if (result.IsVideo)
                {
                    videoFrames++;

                    if (!checkedExact)
                    {
                        for (var i = 0; i < frame.Length; i += 4)
                        {
                            Assert.AreEqual(frame[i], rgba[i], $"Red mismatch at byte {i}.");
                            Assert.AreEqual(frame[i + 1], rgba[i + 1], $"Green mismatch at byte {i}.");
                            Assert.AreEqual(frame[i + 2], rgba[i + 2], $"Blue mismatch at byte {i}.");
                        }

                        checkedExact = true;
                    }
                }
                else if (result.IsAudio)
                {
                    audioFrames += result.AudioFrames;
                    var sampleCount = result.AudioFrames * decoder.Info.AudioChannels;

                    for (var i = 0; i < sampleCount; i++)
                        audioPeak = Math.Max(audioPeak, MathF.Abs(pcm[i]));
                }
            }

            Assert.AreEqual(12, videoFrames);
            Assert.IsTrue(checkedExact, "Expected to decode at least one lossless video frame.");
            Assert.IsTrue(audioFrames >= 15000, $"Expected ~17640 decoded PCM audio frames, got {audioFrames}.");
            Assert.IsTrue(audioPeak > 0.2f, $"Expected non-silent decoded PCM audio, got peak {audioPeak}.");
        }
        finally
        {
            TryDelete(path);
        }
    }

    /// <summary>TryOpen returns false with a diagnostic message for invalid encode dimensions or missing inputs.</summary>
    [TestMethod]
    public void VideoEncoderAndDecoder_InvalidArguments_FailCleanly()
    {
        using var encoder = new VideoEncoder(new FfmpegBackend());
        Assert.IsFalse(encoder.TryOpen("ignored.mp4", VideoEncodeOptions.Mp4((0, 0), 30), out var encodeError));
        Assert.IsFalse(string.IsNullOrWhiteSpace(encodeError));

        using var decoder = new VideoDecoder(new FfmpegBackend());
        Assert.IsFalse(decoder.TryOpen("nonexistent_alvorkit_video_file.mp4", out var decodeError));
        Assert.IsFalse(string.IsNullOrWhiteSpace(decodeError));
    }

    private static string CreateTempMediaPath(string extension) =>
        Path.Combine(Path.GetTempPath(), $"alvorkit-video-test-{Guid.NewGuid():N}{extension}");

    private static void TryDelete(string path)
    {
        if (File.Exists(path))
            File.Delete(path);
    }

    private static byte[] CreateBottomUpRedTopBlueBottom(Vec2i size)
    {
        var rgba = new byte[size.X * size.Y * 4];

        for (var y = 0; y < size.Y; y++)
        {
            var topHalf = y >= size.Y / 2;

            for (var x = 0; x < size.X; x++)
            {
                var offset = (y * size.X + x) * 4;
                rgba[offset] = topHalf ? (byte)230 : (byte)30;
                rgba[offset + 1] = 30;
                rgba[offset + 2] = topHalf ? (byte)30 : (byte)230;
                rgba[offset + 3] = 255;
            }
        }

        return rgba;
    }

    private static byte[] CreateTopDownGreenTopYellowBottom(Vec2i size)
    {
        var rgba = new byte[size.X * size.Y * 4];

        for (var y = 0; y < size.Y; y++)
        {
            var topHalf = y < size.Y / 2;

            for (var x = 0; x < size.X; x++)
            {
                var offset = (y * size.X + x) * 4;
                rgba[offset] = topHalf ? (byte)30 : (byte)230;
                rgba[offset + 1] = 220;
                rgba[offset + 2] = 30;
                rgba[offset + 3] = 255;
            }
        }

        return rgba;
    }

    private static void FillSolid(byte[] rgba, byte r, byte g, byte b)
    {
        for (var i = 0; i < rgba.Length; i += 4)
        {
            rgba[i] = r;
            rgba[i + 1] = g;
            rgba[i + 2] = b;
            rgba[i + 3] = 255;
        }
    }

    private static bool OpenSineWave([NotNullWhen(true)] out IPcmStream? stream, out string error)
    {
        stream = new SineWaveStream(44100, 2, 44100, 440f);
        error = "";
        return true;
    }

    private unsafe class OfflineMa(Ma inner) : MaWrapper(inner)
    {
        public override MaResult EngineInit(MaEngineConfig* pConfig, MaEngine* pEngine)
        {
            var config = pConfig == null ? Inner.EngineConfigInit() : *pConfig;
            config.PDevice = null;
            config.NoDevice = 1;
            return Inner.EngineInit(&config, pEngine);
        }
    }

    private class SineWaveStream : IPcmStream
    {
        private readonly byte[] bytes;
        private long position;

        public long Length => bytes.Length;

        public long Position
        {
            get => position;
            set => position = value;
        }

        public SineWaveStream(int rate, int channels, int frames, float frequency)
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
                var sample = (short)(MathF.Sin(float.Tau * frequency * frame / rate) * 24000f);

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
