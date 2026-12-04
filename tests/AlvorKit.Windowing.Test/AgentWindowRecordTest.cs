namespace AlvorKit;

[TestClass]
public class AgentWindowRecordTest
{
    /// <summary>Verifies AlvorSense record-start/mark/stop captures exact lossless RGB frames and sidecar markers across updates batches.</summary>
    [TestMethod]
    public void AgentWindowCommandLoop_RecordLosslessWithUpdatesBatch_CapturesEveryFrameAndMarkers()
    {
        var path = Path.Combine(Path.GetTempPath(), $"alvorkit-agent-rec-{Guid.NewGuid():N}.mkv");
        var timelinePath = VideoTimelineReader.SidecarPath(path);

        try
        {
            var size = new Vec2u(96, 64);
            var glfw = new WindowingTestGlfw(size);
            var step = 0;
            IFramebufferCapture capture = new DelegateFramebufferCapture(s => CreateFrame(s, step));
            var sinkHost = new FakeAudioSinkHost();
            var script = $"""
                record-start "{path}" --fps 30 --audio
                updates 10 0.0333333333333333
                record-mark midpoint --kind milestone --data "step=10"
                updates 20 0.0333333333333333
                record-stop
                quit
                """;
            using var input = new StringReader(script);
            using var output = new StringWriter(CultureInfo.InvariantCulture);
            using var host = new AgentGlfwWindowHost(
                glfw,
                glfw.Window,
                capture,
                size,
                agentInput: input,
                agentOutput: output,
                audioSinkHost: sinkHost);
            var loop = new WindowLoop(host);
            var pcm = new float[1470 * 2];
            loop.Update += dt =>
            {
                step++;
                sinkHost.OfflineSink?.WriteSamples(pcm, 1470, 44100, 2);
            };
            loop.Render += () => { };

            loop.Run();

            var text = output.ToString();
            StringAssert.Contains(text, "record started");
            StringAssert.Contains(text, "profile=Lossless");
            StringAssert.Contains(text, "audio=true");
            StringAssert.Contains(text, "record mark frame=10");
            StringAssert.Contains(text, "record stopped");
            StringAssert.Contains(text, "frames=30");
            Assert.IsNull(sinkHost.OfflineSink);
            Assert.IsTrue(File.Exists(path));

            using var decoder = new VideoDecoder(new FfmpegBackend());
            decoder.Open(path);
            Assert.AreEqual(new Vec2i(96, 64), decoder.Info.Size);
            Assert.IsTrue(decoder.Info.HasAudio);

            var rgba = new byte[decoder.Info.RgbaByteCount];
            var audioBuf = new float[8192];
            var videoCount = 0;
            var audioFrames = 0L;

            while (true)
            {
                var read = decoder.ReadNext(rgba, audioBuf);

                if (read.IsEndOfStream)
                    break;

                if (read.IsVideo)
                {
                    videoCount++;
                    Assert.AreEqual((byte)(videoCount * 7 % 256), rgba[0], "FFV1 pixel R must be bit-exact.");
                    Assert.AreEqual((byte)123, rgba[1], "FFV1 pixel G must be bit-exact.");
                    Assert.AreEqual((byte)211, rgba[2], "FFV1 pixel B must be bit-exact.");
                }
                else if (read.IsAudio)
                {
                    audioFrames += read.AudioFrames;
                }
            }

            Assert.AreEqual(30, videoCount);
            Assert.AreEqual(30L * 1470L, audioFrames);

            var markers = VideoTimelineReader.ReadForMedia(path);
            Assert.AreEqual(1, markers.Count);
            Assert.AreEqual("milestone", markers[0].Kind);
            Assert.AreEqual("midpoint", markers[0].Label);
            Assert.AreEqual("step=10", markers[0].Data);
            Assert.AreEqual(10, markers[0].FrameIndex);
        }
        finally
        {
            if (File.Exists(path))
                File.Delete(path);

            if (File.Exists(timelinePath))
                File.Delete(timelinePath);
        }
    }

    /// <summary>Verifies that quitting without record-stop still finalizes an open recording cleanly.</summary>
    [TestMethod]
    public void AgentWindowCommandLoop_QuitWhileRecording_AutoFinalizesMediaFile()
    {
        var path = Path.Combine(Path.GetTempPath(), $"alvorkit-agent-autofinalize-{Guid.NewGuid():N}.mkv");
        var timelinePath = VideoTimelineReader.SidecarPath(path);

        try
        {
            var size = new Vec2u(64, 64);
            var glfw = new WindowingTestGlfw(size);
            IFramebufferCapture capture = new DelegateFramebufferCapture(static s => CreateFrame(s, 3));
            var script = $"""
                record-start "{path}" --fps 30
                updates 5 0.0333333333333333
                quit
                """;
            using var input = new StringReader(script);
            using var output = new StringWriter(CultureInfo.InvariantCulture);
            using var host = new AgentGlfwWindowHost(
                glfw, glfw.Window, capture, size, agentInput: input, agentOutput: output);
            var loop = new WindowLoop(host);
            loop.Render += () => { };

            loop.Run();

            using var decoder = new VideoDecoder(new FfmpegBackend());
            decoder.Open(path);
            Assert.IsTrue(decoder.Info.HasVideo);
        }
        finally
        {
            if (File.Exists(path))
                File.Delete(path);

            if (File.Exists(timelinePath))
                File.Delete(timelinePath);
        }
    }

    /// <summary>Verifies record commands fail cleanly when misused or unsupported.</summary>
    [TestMethod]
    public void AgentWindowCommandRunner_RecordErrors_ReportCleanly()
    {
        var size = new Vec2u(64, 64);
        var glfw = new WindowingTestGlfw(size);
        IFramebufferCapture capture = new DelegateFramebufferCapture(static s => new byte[(int)s.X * (int)s.Y * 4]);
        var host = new AgentGlfwWindowHost(glfw, glfw.Window, capture, size);
        using var output = new StringWriter(CultureInfo.InvariantCulture);
        var runner = new AgentWindowCommandRunner(host, output);

        Assert.ThrowsException<InvalidOperationException>(() => runner.Execute("record-stop"));
        Assert.ThrowsException<InvalidOperationException>(() => runner.Execute("record-mark hello"));
        Assert.ThrowsException<InvalidOperationException>(() => runner.Execute("record-start out.mkv"));
    }

    /// <summary>Verifies record-start option parsing, profile/codec inference, and recorder validation guards.</summary>
    [TestMethod]
    public void AgentWindowRecorder_OptionsParsingAndGuards_WorkAsExpected()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"alvorkit-agent-rec-opts-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        var mp4 = Path.Combine(dir, "clip.mp4");
        var gif = Path.Combine(dir, "clip.gif");

        try
        {
            // Option resolution across extensions and explicit overrides
            var inferredMp4 = new AgentRecordStartOptions(mp4, 30, null, null, 0, 1, false);
            var inferredGif = new AgentRecordStartOptions(gif, 15, null, null, 0, 1, true);
            var explicitOverride = new AgentRecordStartOptions(mp4, 30, VideoProfile.Review, FfmpegVideoCodec.VideoCodecMpeg4, 4_000_000, 1, false);
            Assert.AreEqual(VideoProfile.Review, inferredMp4.ResolveProfile());
            Assert.AreEqual(VideoProfile.Gif, inferredGif.ResolveProfile());
            Assert.AreEqual(VideoProfile.Review, explicitOverride.ResolveProfile());
            var encoded = explicitOverride.ToEncodeOptions((64, 48), false);
            Assert.AreEqual(FfmpegVideoCodec.VideoCodecMpeg4, encoded.VideoCodec);
            Assert.AreEqual(4_000_000, encoded.VideoBitrate);

            var size = new Vec2u(64, 48);
            var glfw = new WindowingTestGlfw(size);
            IFramebufferCapture capture = new DelegateFramebufferCapture(static s => CreateFrame(s, 1));
            using var host = new AgentGlfwWindowHost(glfw, glfw.Window, capture, size);
            using var recorder = new AgentWindowRecorder(host, capture, null);

            // Validation guards before starting
            Assert.ThrowsException<ArgumentException>(() => recorder.Start(new("", 30, null, null, 0, 1, false)));
            Assert.ThrowsException<ArgumentOutOfRangeException>(() => recorder.Start(new(mp4, 0, null, null, 0, 1, false)));
            Assert.ThrowsException<ArgumentOutOfRangeException>(() => recorder.Start(new(mp4, 30, null, null, 0, 0, false)));
            Assert.ThrowsException<InvalidOperationException>(() => recorder.Mark("mark", "x", null));
            Assert.ThrowsException<InvalidOperationException>(() => recorder.Stop());
            Assert.ThrowsException<InvalidOperationException>(() => recorder.Start(new(dir, 30, null, null, 0, 1, false)));

            // Start GIF with explicit profile/codec parsing through command loop, test duplicate record-start error
            var script = $"""
                record-start "{gif}" --fps 15 --profile gif --codec gif --stride 2
                updates 2 0.0666666666666667
                record-mark multi word label
                record-stop
                quit
                """;
            using var input = new StringReader(script);
            using var output = new StringWriter(CultureInfo.InvariantCulture);
            using var loopHost = new AgentGlfwWindowHost(glfw, glfw.Window, capture, size, agentInput: input, agentOutput: output);
            var loop = new WindowLoop(loopHost);
            loop.Render += () => { };
            loop.Run();
            StringAssert.Contains(output.ToString(), "profile=Gif");
            StringAssert.Contains(output.ToString(), "label=\"multi word label\"");

            // Codec and profile parser branches via runner (all valid + invalid)
            var badRunner = new AgentWindowCommandRunner(host, output, null, recorder);
            foreach (var validCmd in new[]
            {
                $"record-start \"{mp4}\" --profile review --codec auto --bitrate 5000000",
                $"record-start \"{mp4}\" --profile lossless --codec ffv1",
                $"record-start \"{mp4}\" --codec h264",
                $"record-start \"{mp4}\" --codec hevc",
                $"record-start \"{mp4}\" --codec mpeg4"
            })
            {
                try { badRunner.Execute(validCmd); }
                catch (InvalidOperationException) { }
                finally
                {
                    if (recorder.IsRecording)
                        recorder.Stop();
                }
            }

            // Duplicate start while active + zero-frame GIF trailer failure path
            recorder.Start(new(gif, 15, VideoProfile.Gif, null, 0, 1, false));
            Assert.ThrowsException<InvalidOperationException>(() => recorder.Start(new(gif, 15, VideoProfile.Gif, null, 0, 1, false)));
            Assert.ThrowsException<InvalidOperationException>(() => recorder.Stop());

            Assert.ThrowsException<ArgumentException>(() => badRunner.Execute($"record-start \"{mp4}\" --profile bogus"));
            Assert.ThrowsException<ArgumentException>(() => badRunner.Execute($"record-start \"{mp4}\" --codec bogus"));
        }
        finally
        {
            if (Directory.Exists(dir))
                Directory.Delete(dir, true);
        }
    }

    private static byte[] CreateFrame(Vec2u size, int step)
    {
        var rgba = new byte[(int)size.X * (int)size.Y * 4];
        var r = (byte)(step * 7 % 256);

        for (var i = 0; i < rgba.Length; i += 4)
        {
            rgba[i] = r;
            rgba[i + 1] = 123;
            rgba[i + 2] = 211;
            rgba[i + 3] = 255;
        }

        return rgba;
    }

    private class FakeAudioSinkHost : IOfflineAudioSinkHost
    {
        private IPcmAudioSink? offlineSink;

        public IPcmAudioSink? OfflineSink
        {
            get => offlineSink;
            set => offlineSink = value;
        }
    }
}
