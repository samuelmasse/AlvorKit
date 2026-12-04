namespace AlvorKit;

[TestClass]
public class AudioMixerTest
{
    /// <summary>AudioMixer streams a custom IPcmStream through AudioVfs and renders non-zero offline PCM.</summary>
    [TestMethod]
    public void AudioMixer_StreamAndBus_RendersExpectedGainOffline()
    {
        using var mixer = new AudioMixer(new OfflineMa(new MaBackend()));
        mixer.Open();
        Assert.IsTrue(mixer.IsOpen);
        Assert.IsTrue(mixer.Silent);

        using var bus = mixer.CreateBus();
        bus.SetVolume(0.5f);
        Assert.AreEqual(0.5f, bus.GetVolume(), 0.001f);

        using var voice = mixer.CreateVoice();
        var options = AudioPlayOptions.OneShot(1f, 4410) with { Bus = bus };
        voice.Play(OpenSineWave, options);
        Assert.IsTrue(voice.IsPlaying);

        var pcm = new float[2048 * 2];
        mixer.Render(pcm);

        var peak = 0f;

        for (var i = 0; i < pcm.Length; i++)
            peak = Math.Max(peak, MathF.Abs(pcm[i]));

        Assert.IsTrue(peak > 0.1f && peak < 0.6f, $"Expected bus-scaled peak in (0.1, 0.6), got {peak}");

        voice.Pause(true);
        Assert.IsTrue(voice.IsPaused);
        Assert.IsTrue(voice.IsBusy);

        voice.Pause(false);
        Assert.IsFalse(voice.IsPaused);

        voice.Stop();
        Assert.IsFalse(voice.IsBusy);
    }

    /// <summary>AudioMixer supports 3D listener poses and spatialized voices without audio output hardware.</summary>
    [TestMethod]
    public void AudioMixer_SpatialVoiceAndListener_PansTowardSourceSide()
    {
        using var mixer = new AudioMixer(new OfflineMa(new MaBackend()));
        mixer.Open();
        mixer.Listener().SetPose(Vec3.Zero, (0, 0, -1), Vec3.UnitY);

        using var voice = mixer.CreateVoice();
        voice.Play(OpenMonoSineWave, AudioPlayOptions.Spatial(1f, 4410));
        voice.SetPosition((4, 0, 0));
        voice.SetDistanceRange(1f, 30f);

        var pcm = new float[2048 * 2];
        mixer.Render(pcm);

        var leftEnergy = 0f;
        var rightEnergy = 0f;

        for (var i = 0; i < pcm.Length; i += 2)
        {
            leftEnergy += MathF.Abs(pcm[i]);
            rightEnergy += MathF.Abs(pcm[i + 1]);
        }

        Assert.IsTrue(rightEnergy > leftEnergy, $"Expected right channel ({rightEnergy}) > left ({leftEnergy}).");
    }

    /// <summary>AudioMixer forwards offline PCM chunks produced by Advance into the registered IPcmAudioSink.</summary>
    [TestMethod]
    public void AudioMixer_OfflineSink_ReceivesRenderedSamplesFromAdvance()
    {
        using var mixer = new AudioMixer(new OfflineMa(new MaBackend()));
        mixer.Open();

        var sink = new RecordingSink();
        mixer.SetOfflineSink(sink);

        using var voice = mixer.CreateVoice();
        voice.Play(OpenSineWave, AudioPlayOptions.OneShot(1f, 4410));
        mixer.Advance(0.05);

        Assert.AreEqual(2205, sink.Frames);
        Assert.AreEqual(44100, sink.SampleRate);
        Assert.AreEqual(2, sink.Channels);
        Assert.IsTrue(sink.Peak > 0.2f, $"Expected non-silent audio forwarded to offline sink, got peak {sink.Peak}.");

        mixer.SetOfflineSink(null);
        mixer.Advance(0.05);
        Assert.AreEqual(2205, sink.Frames);
    }

    private class RecordingSink : IPcmAudioSink
    {
        private int frames;
        private int sampleRate;
        private int channels;
        private float peak;

        public int Frames => frames;
        public int SampleRate => sampleRate;
        public int Channels => channels;
        public float Peak => peak;

        public void WriteSamples(ReadOnlySpan<float> samples, int count, int rate, int channelCount)
        {
            frames += count;
            sampleRate = rate;
            channels = channelCount;

            for (var i = 0; i < samples.Length; i++)
                peak = Math.Max(peak, MathF.Abs(samples[i]));
        }
    }

    private static bool OpenSineWave([NotNullWhen(true)] out IPcmStream? stream, out string error)
    {
        stream = new MemoryWaveStream(44100, 2, 4410, 440f);
        error = "";
        return true;
    }

    private static bool OpenMonoSineWave([NotNullWhen(true)] out IPcmStream? stream, out string error)
    {
        stream = new MemoryWaveStream(44100, 1, 4410, 440f);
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

    private class MemoryWaveStream : IPcmStream
    {
        private readonly byte[] bytes;
        private long position;

        public long Length => bytes.Length;

        public long Position
        {
            get => position;
            set => position = value;
        }

        public MemoryWaveStream(int rate, int channels, int frames, float frequency)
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
