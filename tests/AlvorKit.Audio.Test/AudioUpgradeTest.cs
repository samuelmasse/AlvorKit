namespace AlvorKit;

/// <summary>Tests pre-start 3D spatial options, attenuation/cursor/fade APIs, and live float32 <see cref="AudioPcmVoice"/> streaming.</summary>
[TestClass]
public class AudioUpgradeTest
{
    /// <summary>Pre-start 3D spatial options attenuate and pan on the very first rendered frame with zero origin pop.</summary>
    [TestMethod]
    public void AudioVoice_InitialSpatialOptions_AttenuatesAndPansOnFrameZero()
    {
        using var farMixer = new AudioMixer(new OfflineMa(new MaBackend()));
        farMixer.Open();
        farMixer.Listener().SetPose(Vec3.Zero, (0, 0, -1), Vec3.UnitY);

        using var farVoice = farMixer.CreateVoice();
        farVoice.Play(OpenMonoSine, AudioPlayOptions.Spatial(1f, (20f, 0f, 0f), 1f, 30f, 2f));
        var farPcm = new float[256 * 2];
        farMixer.Render(farPcm);

        using var nearMixer = new AudioMixer(new OfflineMa(new MaBackend()));
        nearMixer.Open();
        nearMixer.Listener().SetPose(Vec3.Zero, (0, 0, -1), Vec3.UnitY);

        using var nearVoice = nearMixer.CreateVoice();
        nearVoice.Play(OpenMonoSine, AudioPlayOptions.Spatial(1f, Vec3.Zero, 1f, 30f, 2f));
        var nearPcm = new float[256 * 2];
        nearMixer.Render(nearPcm);

        var farLeft = ChannelEnergy(farPcm, 0);
        var farRight = ChannelEnergy(farPcm, 1);
        var nearPeak = Peak(nearPcm);
        var farPeak = Peak(farPcm);

        Assert.IsTrue(farRight > farLeft * 1.5f, $"Expected strong right pan on frame 0: L={farLeft}, R={farRight}");
        Assert.IsTrue(farPeak < nearPeak * 0.25f, $"Expected strong distance attenuation on frame 0: far={farPeak}, near={nearPeak}");
    }

    /// <summary>GetCursorSeconds tracks playback progress, SetFade ramps amplitude down, and SetAttenuationModel changes falloff.</summary>
    [TestMethod]
    public void AudioVoice_CursorFadeAndAttenuationModel_ProduceObservableAudioChanges()
    {
        using var mixer = new AudioMixer(new OfflineMa(new MaBackend()));
        mixer.Open();
        mixer.Listener().SetPose(Vec3.Zero, (0, 0, -1), Vec3.UnitY);

        using var voice = mixer.CreateVoice();
        voice.Play(OpenMonoSine, AudioPlayOptions.Spatial(1f, (10f, 0f, 0f), 1f, 20f, 1f));

        var first = new float[4410 * 2];
        mixer.Render(first);
        var cursorAfter100ms = voice.GetCursorSeconds();
        Assert.IsTrue(cursorAfter100ms >= 0.08f && cursorAfter100ms <= 0.12f, $"Expected cursor ~0.1s, got {cursorAfter100ms}");

        // Switching to AttenuationModelNone removes distance falloff immediately.
        voice.SetAttenuationModel(MaAttenuationModel.AttenuationModelNone);
        var unattenuated = new float[2048 * 2];
        mixer.Render(unattenuated);
        Assert.IsTrue(Peak(unattenuated) > Peak(first) * 2f,
            $"Expected AttenuationModelNone ({Peak(unattenuated)}) louder than inverse ({Peak(first)}).");

        // Fading down to 0 over 40ms drives amplitude near zero after 60ms.
        voice.SetFade(1f, 0f, 40);
        mixer.Render(new float[3000 * 2]);
        var afterFade = new float[1024 * 2];
        mixer.Render(afterFade);
        Assert.IsTrue(Peak(afterFade) < 0.02f, $"Expected near-silence after fade-out, got {Peak(afterFade)}");
    }

    /// <summary>AudioPcmVoice pads underruns with silence, resamples live float32 PCM, handles wraparound, and ends cleanly on Complete.</summary>
    [TestMethod]
    public void AudioPcmVoice_LiveRingStream_ResamplesPadsUnderrunsAndCompletesCleanly()
    {
        using var mixer = new AudioMixer(new OfflineMa(new MaBackend()));
        mixer.Open();

        // Stream 22050 Hz stereo PCM into a 44100 Hz mixer (matching typical video soundtrack resampling).
        using var pcmVoice = mixer.CreatePcmVoice(22050, 2, 1024);
        Assert.IsTrue(pcmVoice.IsPlaying);
        Assert.AreEqual(22050, pcmVoice.SampleRate);
        Assert.AreEqual(2, pcmVoice.Channels);
        Assert.AreEqual(1024, pcmVoice.AvailableWriteFrames);

        // Underrun before data arrives outputs silence while keeping voice active.
        var silence = new float[512 * 2];
        mixer.Render(silence);
        Assert.AreEqual(0f, Peak(silence), 0.0001f);
        Assert.IsTrue(pcmVoice.IsPlaying);

        // Push a sine wave in two chunks wrapping past the ring buffer boundary.
        var chunk = MakeInterleavedSine(22050, 2, 700, 440f);
        var w1 = pcmVoice.Write(chunk);
        Assert.AreEqual(700, w1);
        Assert.AreEqual(700, pcmVoice.AvailableReadFrames);

        var rendered1 = new float[1024 * 2];
        mixer.Render(rendered1);
        Assert.IsTrue(Peak(rendered1) > 0.3f, $"Expected non-silent resampled PCM, got peak {Peak(rendered1)}");
        Assert.IsTrue(pcmVoice.GetCursorSeconds() > 0f);

        // Second write wraps across the 1024-frame ring boundary.
        var w2 = pcmVoice.Write(chunk);
        Assert.AreEqual(700, w2);

        pcmVoice.Complete();
        Assert.IsTrue(pcmVoice.IsCompleted);

        // Drain remaining frames until voice finishes cleanly.
        var drain = new float[4096 * 2];
        mixer.Render(drain);
        Assert.IsTrue(Peak(drain) > 0.2f);
        mixer.Render(drain);
        Assert.IsFalse(pcmVoice.IsPlaying);
    }

    /// <summary>AudioPcmVoice validates sample alignment and ring capacity boundaries cleanly.</summary>
    [TestMethod]
    public void AudioPcmVoice_InvalidChannelAlignmentAndClear_BehaveCleanly()
    {
        using var mixer = new AudioMixer(new OfflineMa(new MaBackend()));
        mixer.Open();
        using var voice = mixer.CreatePcmVoice(44100, 2, 256);

        Assert.ThrowsException<ArgumentException>(() => voice.Write([0.1f, 0.2f, 0.3f]));

        var oversized = new float[400 * 2];
        var written = voice.Write(oversized);
        Assert.AreEqual(256, written);
        Assert.AreEqual(0, voice.AvailableWriteFrames);

        voice.Clear();
        Assert.AreEqual(0, voice.AvailableReadFrames);
        Assert.AreEqual(256, voice.AvailableWriteFrames);
    }

    private static float[] MakeInterleavedSine(int sampleRate, int channels, int frames, float freq)
    {
        var data = new float[frames * channels];

        for (var f = 0; f < frames; f++)
        {
            var value = MathF.Sin(float.Tau * freq * f / sampleRate) * 0.8f;

            for (var ch = 0; ch < channels; ch++)
                data[(f * channels) + ch] = value;
        }

        return data;
    }

    private static float Peak(ReadOnlySpan<float> samples)
    {
        var max = 0f;

        for (var i = 0; i < samples.Length; i++)
            max = MathF.Max(max, MathF.Abs(samples[i]));

        return max;
    }

    private static float ChannelEnergy(ReadOnlySpan<float> stereo, int channel)
    {
        var sum = 0f;

        for (var i = channel; i < stereo.Length; i += 2)
            sum += MathF.Abs(stereo[i]);

        return sum;
    }

    private static bool OpenMonoSine([NotNullWhen(true)] out IPcmStream? stream, out string error)
    {
        stream = new MemoryPcmStream(BuildMonoWav(44100, 44100, 440f));
        error = "";
        return true;
    }

    private static byte[] BuildMonoWav(int rate, int frames, float frequency)
    {
        var dataBytes = frames * sizeof(short);
        var bytes = new byte[44 + dataBytes];
        Encoding.ASCII.GetBytes("RIFF").CopyTo(bytes, 0);
        BitConverter.TryWriteBytes(bytes.AsSpan(4, 4), (uint)(36 + dataBytes));
        Encoding.ASCII.GetBytes("WAVEfmt ").CopyTo(bytes, 8);
        BitConverter.TryWriteBytes(bytes.AsSpan(16, 4), 16u);
        BitConverter.TryWriteBytes(bytes.AsSpan(20, 2), (ushort)1);
        BitConverter.TryWriteBytes(bytes.AsSpan(22, 2), (ushort)1);
        BitConverter.TryWriteBytes(bytes.AsSpan(24, 4), (uint)rate);
        BitConverter.TryWriteBytes(bytes.AsSpan(28, 4), (uint)(rate * sizeof(short)));
        BitConverter.TryWriteBytes(bytes.AsSpan(32, 2), (ushort)sizeof(short));
        BitConverter.TryWriteBytes(bytes.AsSpan(34, 2), (ushort)16);
        Encoding.ASCII.GetBytes("data").CopyTo(bytes, 36);
        BitConverter.TryWriteBytes(bytes.AsSpan(40, 4), (uint)dataBytes);

        var samples = MemoryMarshal.Cast<byte, short>(bytes.AsSpan(44));

        for (var frame = 0; frame < frames; frame++)
            samples[frame] = (short)(MathF.Sin(float.Tau * frequency * frame / rate) * 24000f);

        return bytes;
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
