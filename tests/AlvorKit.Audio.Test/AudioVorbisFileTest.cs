namespace AlvorKit;

/// <summary>Tests bundled Vorbis decoding, external disk file streaming, crossfading, and file error handling.</summary>
[TestClass]
public class AudioVorbisFileTest
{
    private static string TonePath => Path.Combine(AppContext.BaseDirectory, "tone.ogg");

    /// <summary>Streams an external .ogg file from disk across its loop boundary and releases the file handle on Stop.</summary>
    [TestMethod]
    public void AudioVoice_TryPlayFile_StreamsLoopingOggAndReleasesHandleOnStop()
    {
        using var workspace = TempWorkspace.Create("AlvorKit.Audio.Vorbis");
        var copiedPath = Path.Combine(workspace.Root, "music.ogg");
        File.Copy(TonePath, copiedPath);

        using var mixer = new AudioMixer(new OfflineMa(new MaBackend()), 48000, 2);
        mixer.Open();

        using var voice = mixer.CreateVoice();
        var started = voice.TryPlayFile(copiedPath, AudioPlayOptions.Looping(1f, 0), out var error);

        Assert.IsTrue(started, error);
        Assert.AreEqual("", error);
        Assert.IsTrue(voice.IsPlaying);

        var firstChunk = new float[4800 * 2];
        mixer.Render(firstChunk);
        AssertFiniteAndAudible(firstChunk, "initial Vorbis chunk");

        // Render past the 1.0 s (48,000-frame) end of tone.ogg to verify looping across the boundary.
        var scratch = new float[4800 * 2];

        for (var i = 0; i < 10; i++)
            mixer.Render(scratch);

        var wrappedChunk = new float[4800 * 2];
        mixer.Render(wrappedChunk);
        AssertFiniteAndAudible(wrappedChunk, "post-loop Vorbis chunk");
        Assert.IsTrue(voice.IsPlaying);
        Assert.IsTrue(voice.GetCursorSeconds() > 0f);
        Assert.IsNull(mixer.Failure);

        voice.Stop();
        Assert.IsFalse(voice.IsBusy);

        // Deleting the file proves Stop() closed the underlying FileStream handle.
        File.Delete(copiedPath);
        Assert.IsFalse(File.Exists(copiedPath));
    }

    /// <summary>Decodes an in-memory .ogg Vorbis stream through AudioMixer's Vorbis-enabled resource manager.</summary>
    [TestMethod]
    public void AudioVoice_TryPlayMemory_DecodesVorbisOggOffline()
    {
        using var mixer = new AudioMixer(new OfflineMa(new MaBackend()), 48000, 2);
        mixer.Open();

        using var voice = mixer.CreateVoice();
        var bytes = File.ReadAllBytes(TonePath);
        var started = voice.TryPlayMemory(bytes, ".ogg", AudioPlayOptions.OneShot(1f), out var error);

        Assert.IsTrue(started, error);
        Assert.AreEqual("", error);

        var pcm = new float[4096 * 2];
        mixer.Render(pcm);
        AssertFiniteAndAudible(pcm, "in-memory Vorbis chunk");
        Assert.IsNull(mixer.Failure);
    }

    /// <summary>Streams the same disk .ogg file concurrently across two voices and crossfades them with SetFade.</summary>
    [TestMethod]
    public void AudioVoice_TryPlayFile_CrossfadeWithSetFade_RampsOutgoingDownAndIncomingUp()
    {
        using var outgoingMixer = new AudioMixer(new OfflineMa(new MaBackend()), 48000, 2);
        using var incomingMixer = new AudioMixer(new OfflineMa(new MaBackend()), 48000, 2);
        outgoingMixer.Open();
        incomingMixer.Open();

        using var outgoing = outgoingMixer.CreateVoice();
        using var incoming = incomingMixer.CreateVoice();

        Assert.IsTrue(outgoing.TryPlayFile(TonePath, AudioPlayOptions.Looping(1f, 0), out var outError), outError);
        Assert.IsTrue(incoming.TryPlayFile(TonePath, AudioPlayOptions.Looping(1f, 0), out var inError), inError);

        outgoing.SetFade(1f, 0f, 40);
        incoming.SetFade(0f, 1f, 40);

        var startOut = new float[128 * 2];
        var startIn = new float[128 * 2];
        outgoingMixer.Render(startOut);
        incomingMixer.Render(startIn);

        outgoingMixer.Render(new float[3000 * 2]);
        incomingMixer.Render(new float[3000 * 2]);

        var endOut = new float[1024 * 2];
        var endIn = new float[1024 * 2];
        outgoingMixer.Render(endOut);
        incomingMixer.Render(endIn);

        Assert.IsTrue(Peak(startOut) > 0.2f, $"Expected audible outgoing start, got {Peak(startOut)}.");
        Assert.IsTrue(Peak(endOut) < 0.02f, $"Expected silent outgoing end after fade, got {Peak(endOut)}.");
        Assert.IsTrue(Peak(startIn) < 0.1f, $"Expected quiet incoming start, got {Peak(startIn)}.");
        Assert.IsTrue(Peak(endIn) > 0.2f, $"Expected audible incoming end after fade, got {Peak(endIn)}.");
    }

    /// <summary>Rejects unopened mixer, empty, missing, and extensionless paths cleanly without poisoning AudioMixer.Failure.</summary>
    [TestMethod]
    public void AudioVoice_TryPlayFile_InvalidOrMissingPaths_FailCleanlyWithoutPoisoningMixer()
    {
        using var unopenedMixer = new AudioMixer(new OfflineMa(new MaBackend()), 48000, 2);
        using var unopenedVoice = unopenedMixer.CreateVoice();
        Assert.IsFalse(unopenedVoice.TryPlayFile(TonePath, AudioPlayOptions.OneShot(1f), out var unopenedError));
        StringAssert.Contains(unopenedError, "not open");

        using var workspace = TempWorkspace.Create("AlvorKit.Audio.Errors");
        var noExtensionPath = workspace.Write("track_without_ext", "not audio");
        var missingPath = Path.Combine(workspace.Root, "missing.ogg");

        using var mixer = new AudioMixer(new OfflineMa(new MaBackend()), 48000, 2);
        mixer.Open();

        using var voice = mixer.CreateVoice();
        Assert.IsFalse(voice.TryPlayFile("   ", AudioPlayOptions.OneShot(1f), out var emptyError));
        Assert.AreNotEqual("", emptyError);
        Assert.IsNull(mixer.Failure);

        Assert.IsFalse(voice.TryPlayFile(missingPath, AudioPlayOptions.OneShot(1f), out var missingError));
        Assert.AreNotEqual("", missingError);
        Assert.IsNull(mixer.Failure);

        Assert.IsFalse(voice.TryPlayFile(noExtensionPath, AudioPlayOptions.OneShot(1f), out var noExtError));
        Assert.AreNotEqual("", noExtError);
        Assert.IsNull(mixer.Failure);

        Assert.IsTrue(voice.TryPlayFile(TonePath, AudioPlayOptions.OneShot(1f), out var okError), okError);
        var pcm = new float[2048 * 2];
        mixer.Render(pcm);
        AssertFiniteAndAudible(pcm, "recovery Vorbis chunk");
        Assert.IsNull(mixer.Failure);
    }

    private static void AssertFiniteAndAudible(ReadOnlySpan<float> samples, string label)
    {
        var peak = 0f;

        for (var i = 0; i < samples.Length; i++)
        {
            Assert.IsTrue(float.IsFinite(samples[i]), $"Non-finite sample in {label}.");
            peak = MathF.Max(peak, MathF.Abs(samples[i]));
        }

        Assert.IsTrue(peak > 0.2f, $"Expected audible PCM in {label}, got peak {peak}.");
    }

    private static float Peak(ReadOnlySpan<float> samples)
    {
        var max = 0f;

        for (var i = 0; i < samples.Length; i++)
            max = MathF.Max(max, MathF.Abs(samples[i]));

        return max;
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
}
