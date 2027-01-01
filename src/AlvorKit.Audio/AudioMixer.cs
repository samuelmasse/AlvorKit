namespace AlvorKit;

/// <summary>Thin miniaudio engine and streaming resource manager owner with offline rendering support.</summary>
public unsafe class AudioMixer(Ma ma, int sampleRate, int channels) : IDisposable
{
    private readonly AudioVfs files = new();
    private readonly IOfflineAudioSinkHost? sinkHost = ma as IOfflineAudioSinkHost;
    private readonly int sampleRate = sampleRate > 0
        ? sampleRate
        : throw new ArgumentOutOfRangeException(nameof(sampleRate), "Sample rate must be positive.");
    private readonly int channels = channels > 0
        ? channels
        : throw new ArgumentOutOfRangeException(nameof(channels), "Channel count must be positive.");
    private MaResourceManager* resources;
    private MaEngine* engine;
    private IPcmAudioSink? offlineSink;
    private double fractionalFrames;

    /// <summary>Gets the configured output sample rate in Hz.</summary>
    public int SampleRate => sampleRate;
    /// <summary>Gets the configured output channel count.</summary>
    public int Channels => channels;
    /// <summary>Gets whether the mixer engine has been initialized.</summary>
    public bool IsOpen => engine != null;
    /// <summary>Gets whether the mixer is running without an audio output device.</summary>
    public bool Silent => engine != null && ma.EngineGetDevice(engine) == null;
    /// <summary>Gets the first background stream failure recorded, if any.</summary>
    public string? Failure => files.Failure;

    /// <summary>Creates a stereo 44.1 kHz mixer using the supplied miniaudio backend.</summary>
    public AudioMixer(Ma ma) : this(ma, 44100, 2) { }

    /// <summary>Initializes the streaming resource manager and engine, throwing on failure.</summary>
    public void Open()
    {
        if (!TryOpen(out var error))
            throw new InvalidDataException(error);
    }

    /// <summary>Attempts to initialize the streaming resource manager and engine without throwing.</summary>
    public bool TryOpen(out string error)
    {
        if (engine != null)
        {
            error = "";
            return true;
        }

        var resourceConfig = ma.ResourceManagerConfigInitVorbis();
        resourceConfig.Pvfs = files.Address;
        resourceConfig.DecodedFormat = MaFormat.FormatF32;
        resources = (MaResourceManager*)NativeMemory.AllocZeroed((nuint)sizeof(MaResourceManager));
        var result = ma.ResourceManagerInit(&resourceConfig, resources);

        if (result != MaResult.Success)
        {
            NativeMemory.Free(resources);
            resources = null;
            error = FormatError(result, "initialize audio resource manager");
            return false;
        }

        var config = ma.EngineConfigInit();
        config.PResourceManager = resources;
        config.Channels = (uint)channels;
        config.SampleRate = (uint)sampleRate;
        engine = (MaEngine*)NativeMemory.AllocZeroed((nuint)sizeof(MaEngine));
        result = ma.EngineInit(&config, engine);

        if (result != MaResult.Success)
        {
            NativeMemory.Free(engine);
            engine = null;
            ma.ResourceManagerUninit(resources);
            NativeMemory.Free(resources);
            resources = null;
            error = FormatError(result, "initialize audio engine");
            return false;
        }

        error = "";
        return true;
    }

    /// <summary>Sets linear master output volume.</summary>
    public void SetMasterVolume(float volume)
    {
        if (engine != null)
            ma.EngineSetVolume(engine, volume);
    }

    /// <summary>Registers or clears an optional sink that receives offline PCM chunks rendered by <see cref="Advance"/>.</summary>
    public void SetOfflineSink(IPcmAudioSink? sink) => offlineSink = sink;

    /// <summary>Returns the primary 3D listener handle (slot 0).</summary>
    public AudioListener Listener() => new(ma, engine, 0);

    /// <summary>Returns the 3D listener handle for the given slot index.</summary>
    public AudioListener Listener(uint index) => new(ma, engine, index);

    /// <summary>Creates a voice bound to this mixer.</summary>
    public AudioVoice CreateVoice() => new(ma, engine, files);

    /// <summary>Creates a live float32 PCM ring-buffered voice with default one-shot gain.</summary>
    public AudioPcmVoice CreatePcmVoice(int sourceSampleRate, int sourceChannels, int capacityFrames) =>
        CreatePcmVoice(sourceSampleRate, sourceChannels, capacityFrames, AudioPlayOptions.OneShot(1f));

    /// <summary>Creates a live float32 PCM ring-buffered voice bound to this mixer, throwing on failure.</summary>
    public AudioPcmVoice CreatePcmVoice(int sourceSampleRate, int sourceChannels, int capacityFrames, AudioPlayOptions options)
    {
        if (!TryCreatePcmVoice(sourceSampleRate, sourceChannels, capacityFrames, options, out var voice, out var error))
            throw new InvalidDataException(error);

        return voice;
    }

    /// <summary>Attempts to create a live float32 PCM ring-buffered voice bound to this mixer.</summary>
    public bool TryCreatePcmVoice(
        int sourceSampleRate, int sourceChannels, int capacityFrames, AudioPlayOptions options,
        [NotNullWhen(true)] out AudioPcmVoice? voice, out string error) =>
        AudioPcmVoice.TryCreate(ma, engine, sourceSampleRate, sourceChannels, capacityFrames, options, out voice, out error);

    /// <summary>Creates a top-level sub-mix bus, throwing on failure.</summary>
    public AudioBus CreateBus() => CreateBus(null);

    /// <summary>Creates a sub-mix bus attached to an optional parent bus, throwing on failure.</summary>
    public AudioBus CreateBus(AudioBus? parent)
    {
        if (!TryCreateBus(parent, out var bus, out var error))
            throw new InvalidDataException(error);

        return bus;
    }

    /// <summary>Attempts to create a sub-mix bus attached to an optional parent bus.</summary>
    public bool TryCreateBus(AudioBus? parent, [NotNullWhen(true)] out AudioBus? bus, out string error)
    {
        bus = null;

        if (engine == null)
        {
            error = "Audio mixer is not open.";
            return false;
        }

        var group = (MaSound*)NativeMemory.AllocZeroed((nuint)sizeof(MaSound));
        var parentHandle = parent != null ? parent.Handle : null;
        var result = ma.SoundGroupInit(engine, 0, parentHandle, group);

        if (result != MaResult.Success)
        {
            NativeMemory.Free(group);
            error = FormatError(result, "initialize audio bus");
            return false;
        }

        bus = new(ma, group);
        error = "";
        return true;
    }

    /// <summary>Advances a device-free engine by the elapsed frame duration.</summary>
    public void Advance(double seconds)
    {
        if (!Silent)
            return;

        fractionalFrames += seconds * sampleRate;
        var frames = (long)fractionalFrames;
        fractionalFrames -= frames;
        var chunkLength = 512 * channels;
        Span<float> scratch = chunkLength <= 2048 ? stackalloc float[chunkLength] : new float[chunkLength];

        while (frames > 0)
        {
            var count = (int)Math.Min(frames, 512);
            var slice = scratch[..(count * channels)];

            if (!TryRender(slice, out var error))
            {
                files.Record(error);
                return;
            }

            var sink = offlineSink ?? sinkHost?.OfflineSink;
            sink?.WriteSamples(slice, count, sampleRate, channels);
            frames -= count;
        }
    }

    /// <summary>Renders interleaved floating-point samples from a device-free engine or throws on failure.</summary>
    public void Render(Span<float> output)
    {
        if (!TryRender(output, out var error))
            throw new InvalidDataException(error);
    }

    /// <summary>Attempts to render interleaved floating-point samples from a device-free engine.</summary>
    public bool TryRender(Span<float> output, out string error)
    {
        if (!Silent)
        {
            error = "Offline mixing requires a device-free miniaudio engine.";
            return false;
        }

        var frames = (ulong)(output.Length / channels);
        ulong read = 0;
        MaResult result;

        fixed (float* samples = output)
            result = ma.EngineReadPcmFrames(engine, (nint)samples, frames, (nint)(&read));

        if (result != MaResult.Success)
        {
            error = FormatError(result, "render offline audio");
            return false;
        }

        output[((int)read * channels)..].Clear();
        error = "";
        return true;
    }

    /// <summary>Formats a miniaudio failure diagnostic.</summary>
    public static string FormatError(MaResult result, string operation) => $"Could not {operation} ({result}).";

    /// <summary>Shuts down the engine, resource manager, and virtual file system idempotently.</summary>
    public void Dispose()
    {
        if (engine != null)
        {
            ma.EngineUninit(engine);
            NativeMemory.Free(engine);
            engine = null;
        }

        if (resources != null)
        {
            ma.ResourceManagerUninit(resources);
            NativeMemory.Free(resources);
            resources = null;
        }

        files.Dispose();
    }
}
