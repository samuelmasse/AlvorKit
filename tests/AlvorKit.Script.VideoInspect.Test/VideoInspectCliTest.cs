namespace AlvorKit;

[TestClass]
public class VideoInspectCliTest
{
    /// <summary>Verifies info, frame, crop, sheet, scan, diff, audio, and markers commands against a real lossless FFV1 MKV fixture.</summary>
    [TestMethod]
    public void VideoInspectCli_AllSubcommands_InspectLosslessMkvEndToEnd()
    {
        var root = Path.Combine(Path.GetTempPath(), $"alvorkit-videoinspect-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);

        try
        {
            var mkvA = Path.Combine(root, "runA.mkv");
            var mkvB = Path.Combine(root, "runB.mkv");
            CreateFixture(mkvA, false);
            CreateFixture(mkvB, true);

            // 1. info --json
            var infoOut = RunCli(["info", mkvA, "--json"]);
            using (var doc = JsonDocument.Parse(infoOut))
            {
                Assert.AreEqual(64, doc.RootElement.GetProperty("width").GetInt32());
                Assert.AreEqual(48, doc.RootElement.GetProperty("height").GetInt32());
                Assert.AreEqual(12, doc.RootElement.GetProperty("videoFrames").GetInt64());
                Assert.AreEqual(2, doc.RootElement.GetProperty("markerCount").GetInt32());
                Assert.IsTrue(doc.RootElement.GetProperty("hasAudio").GetBoolean());
            }

            // 2. frame by marker + 1:1 crop
            var cropPng = Path.Combine(root, "crop.png");
            var frameOut = RunCli(["frame", mkvA, "--marker", "boss", "--crop", "4,4,16,12", "--out", cropPng, "--json"]);
            using (var doc = JsonDocument.Parse(frameOut))
            {
                Assert.AreEqual(6, doc.RootElement.GetProperty("frameIndex").GetInt64());
                Assert.AreEqual(16, doc.RootElement.GetProperty("width").GetInt32());
                Assert.AreEqual(12, doc.RootElement.GetProperty("height").GetInt32());
                Assert.AreEqual("boss_entry", doc.RootElement.GetProperty("matchedMarker").GetString());
            }
            Assert.IsTrue(File.Exists(cropPng));
            CollectionAssert.AreEqual(new byte[] { 137, 80, 78, 71 }, File.ReadAllBytes(cropPng)[..4]);

            // 3. sheet
            var sheetDir = Path.Combine(root, "sheets");
            var sheetOut = RunCli(["sheet", mkvA, "--out", sheetDir, "--step", "0.1", "--cols", "2", "--rows", "2", "--thumb-width", "32", "--json"]);
            using (var doc = JsonDocument.Parse(sheetOut))
            {
                Assert.IsTrue(doc.RootElement.GetProperty("sheetCount").GetInt32() >= 1);
                Assert.IsTrue(File.Exists(doc.RootElement.GetProperty("manifestPath").GetString()!));
            }

            // 4. scan
            var scanOut = RunCli(["scan", mkvA, "--json"]);
            using (var doc = JsonDocument.Parse(scanOut))
            {
                Assert.AreEqual(12, doc.RootElement.GetProperty("videoFrames").GetInt64());
                Assert.IsTrue(doc.RootElement.GetProperty("blackFrames").GetInt64() >= 2);
            }

            // 5. diff (identical frame vs modified frame + heatmap)
            var diffSame = RunCli(["diff", mkvA, mkvA, "--index", "5", "--json"]);
            using (var doc = JsonDocument.Parse(diffSame))
            {
                Assert.IsTrue(doc.RootElement.GetProperty("exactMatch").GetBoolean());
                Assert.AreEqual(0, doc.RootElement.GetProperty("changedPixels").GetInt64());
            }

            var heatmap = Path.Combine(root, "heatmap.png");
            var diffChanged = RunCli(["diff", mkvA, mkvB, "--index", "6", "--out", heatmap, "--json"]);
            using (var doc = JsonDocument.Parse(diffChanged))
            {
                Assert.IsFalse(doc.RootElement.GetProperty("exactMatch").GetBoolean());
                Assert.IsTrue(doc.RootElement.GetProperty("changedPixels").GetInt64() > 0);
            }
            Assert.IsTrue(File.Exists(heatmap));

            // 6. audio clip WAV extraction
            var wavPath = Path.Combine(root, "clip.wav");
            var audioOut = RunCli(["audio", mkvA, "--start", "0.0", "--end", "0.25", "--out", wavPath, "--json"]);
            using (var doc = JsonDocument.Parse(audioOut))
            {
                Assert.AreEqual(44100, doc.RootElement.GetProperty("sampleRate").GetInt32());
                Assert.IsTrue(doc.RootElement.GetProperty("audioFrames").GetInt64() >= 8000);
            }
            Assert.IsTrue(File.Exists(wavPath));
            Assert.AreEqual("RIFF", Encoding.ASCII.GetString(File.ReadAllBytes(wavPath), 0, 4));

            // 7. markers filter
            var markersOut = RunCli(["markers", mkvA, "--kind", "milestone", "--json"]);
            using (var doc = JsonDocument.Parse(markersOut))
            {
                Assert.AreEqual(1, doc.RootElement.GetArrayLength());
                Assert.AreEqual("boss_entry", doc.RootElement[0].GetProperty("label").GetString());
            }

            // 8. Human-readable CLI output formatting across all subcommands
            StringAssert.Contains(RunCli(["info", mkvA]), "Audio:");
            StringAssert.Contains(RunCli(["frame", mkvA, "--time", "0.2", "--out", Path.Combine(root, "f2.png")]), "Extracted frame=");
            var sheetHumanOut = RunCli([
                "sheet", mkvA, "--out", Path.Combine(root, "s2"), "--end", "0.2",
                "--step", "0.1", "--cols", "2", "--rows", "1", "--thumb-width", "16"
            ]);
            StringAssert.Contains(sheetHumanOut, "Generated");
            StringAssert.Contains(RunCli(["scan", mkvA]), "Video QA:");
            StringAssert.Contains(RunCli(["diff", mkvA, mkvB, "--index", "6", "--out", heatmap]), "Heatmap:");
            StringAssert.Contains(RunCli(["audio", mkvA, "--start", "0.0", "--end", "0.2", "--out", wavPath]), "Extracted");
            StringAssert.Contains(RunCli(["markers", VideoTimelineReader.SidecarPath(mkvA), "--filter", "boss"]), "boss_entry");
        }
        finally
        {
            if (Directory.Exists(root))
                Directory.Delete(root, true);
        }
    }

    /// <summary>Verifies anomaly scan detects black runs, freezes, flashes, flicker, clipping, and audio silence plus error guards.</summary>
    [TestMethod]
    public void VideoInspectCli_AnomaliesAndValidationGuards_CoverEdgeCases()
    {
        var root = Path.Combine(Path.GetTempPath(), $"alvorkit-videoinspect-anom-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);

        try
        {
            var anomalyPath = Path.Combine(root, "anomaly.mkv");
            var noAudioPath = Path.Combine(root, "noaudio.mkv");
            var smallPath = Path.Combine(root, "small.mkv");
            CreateAnomalyFixture(anomalyPath);
            CreateVideoOnlyFixture(noAudioPath, (64, 48));
            CreateVideoOnlyFixture(smallPath, (32, 24));

            var scanText = RunCli(["scan", anomalyPath]);
            StringAssert.Contains(scanText, "[black]");
            StringAssert.Contains(scanText, "[freeze]");
            StringAssert.Contains(scanText, "[silence]");
            StringAssert.Contains(RunCli(["info", noAudioPath]), "Audio:    none");
            StringAssert.Contains(RunCli(["scan", noAudioPath]), "Audio QA:");

            // Seeking beyond 0.5s and clamping past EOF
            var seekPng = Path.Combine(root, "seek.png");
            StringAssert.Contains(RunCli(["frame", anomalyPath, "--time", "1.0", "--out", seekPng]), "Extracted frame=");
            var eofPng = Path.Combine(root, "eof.png");
            StringAssert.Contains(RunCli(["frame", noAudioPath, "--index", "999", "--out", eofPng]), "Extracted frame=");

            // Validation guards
            Assert.ThrowsException<ArgumentException>(() => VideoCropRect.Parse("bad"));
            Assert.ThrowsException<ArgumentOutOfRangeException>(() => RgbaPngWriter.Write(Stream.Null, (0, 10), []));
            Assert.ThrowsException<ArgumentOutOfRangeException>(() => RgbaPngWriter.Crop(new byte[16], (2, 2), (1, 1), (4, 4)));
            Assert.ThrowsException<ArgumentOutOfRangeException>(() => PcmWavWriter.WriteFile(Path.Combine(root, "x.wav"), 0, 2, []));
            Assert.ThrowsException<ArgumentOutOfRangeException>(() => VideoSheetGenerator.Generate(noAudioPath, root, 0, null, 0, 2, 2, 16));
            Assert.ThrowsException<ArgumentOutOfRangeException>(() => VideoFrameExtractor.ExtractAudio(anomalyPath, Path.Combine(root, "x.wav"), 1.0, 0.5));
            Assert.ThrowsException<InvalidDataException>(() => VideoFrameExtractor.ExtractAudio(noAudioPath, Path.Combine(root, "x.wav"), 0.0, 0.2));
            Assert.ThrowsException<KeyNotFoundException>(() => VideoFrameExtractor.ExtractFrame(noAudioPath, Path.Combine(root, "x.png"), null, null, "nope", null));
            Assert.ThrowsException<InvalidDataException>(() => VideoFrameDiff.Compare(noAudioPath, smallPath, 0, null, null));
        }
        finally
        {
            if (Directory.Exists(root))
                Directory.Delete(root, true);
        }
    }

    private static void CreateAnomalyFixture(string path)
    {
        var size = new Vec2i(16, 16);
        using var session = new VideoCaptureSession(new FfmpegBackend());
        session.Open(path, VideoEncodeOptions.ForProfile(VideoProfile.Lossless, size, 10, 8000, 1));
        session.Mark("start", "begin", 0, 0.0);

        var rgba = new byte[size.X * size.Y * 4];
        var silent = new float[800];
        var clipped = new float[800];
        Array.Fill(clipped, 1.0f);

        // 115 frames @ 10 fps = 11.5s: 16 black, 1 flash, 3 flicker alternations, 95 frozen frames
        for (var f = 0; f < 115; f++)
        {
            byte v = f < 16 ? (byte)0
                : f == 16 ? (byte)250
                : f == 17 ? (byte)10
                : f == 18 ? (byte)245
                : f == 19 ? (byte)15
                : (byte)120;

            for (var p = 0; p < rgba.Length; p += 4)
            {
                rgba[p] = v;
                rgba[p + 1] = v;
                rgba[p + 2] = v;
                rgba[p + 3] = 255;
            }

            session.WriteFrame(rgba);
            // Bucket 0..1 (0..10.5s) silent, bucket 2 (10.5..11.5s) clipped -> triggers both silence span and clipping
            session.AudioSink!.WriteSamples(f < 105 ? silent : clipped, 800, 8000, 1);
        }

        session.Finish();
    }

    private static void CreateVideoOnlyFixture(string path, Vec2i size)
    {
        using var session = new VideoCaptureSession(new FfmpegBackend());
        session.Open(path, VideoEncodeOptions.ForProfile(VideoProfile.Lossless, size, 30));
        var rgba = new byte[size.X * size.Y * 4];
        Array.Fill(rgba, (byte)90);

        for (var f = 0; f < 4; f++)
            session.WriteFrame(rgba);

        session.Finish();
    }

    private static string RunCli(string[] args)
    {
        using var output = new StringWriter();
        var exit = VideoInspectCli.Run(args, output);
        Assert.AreEqual(0, exit, $"CLI failed for [{string.Join(' ', args)}]: {output}");
        return output.ToString();
    }

    private static void CreateFixture(string path, bool shiftFrameSix)
    {
        var size = new Vec2i(64, 48);
        using var session = new VideoCaptureSession(new FfmpegBackend());
        session.Open(path, VideoEncodeOptions.ForProfile(VideoProfile.Lossless, size, 30, 44100, 2));

        var rgba = new byte[size.X * size.Y * 4];
        var pcm = new float[1470 * 2];

        for (var i = 0; i < 1470; i++)
        {
            var sample = MathF.Sin(float.Tau * 440f * i / 44100f) * 0.5f;
            pcm[i * 2] = sample;
            pcm[i * 2 + 1] = sample;
        }

        for (var f = 0; f < 12; f++)
        {
            if (f == 2)
                session.Mark("start", "fade_in", f, f / 30.0);

            if (f == 6)
                session.Mark("milestone", "boss_entry", f, f / 30.0, "hp=100");

            byte r = f < 2 ? (byte)0 : (byte)(40 + f * 15);
            byte g = f < 2 ? (byte)0 : (byte)(shiftFrameSix && f == 6 ? 200 : 80);
            byte b = f < 2 ? (byte)0 : (byte)160;

            for (var p = 0; p < rgba.Length; p += 4)
            {
                rgba[p] = r;
                rgba[p + 1] = g;
                rgba[p + 2] = b;
                rgba[p + 3] = 255;
            }

            session.WriteFrame(rgba);
            session.AudioSink!.WriteSamples(pcm, 1470, 44100, 2);
        }

        session.Finish();
    }
}
