namespace AlvorKit;

/// <summary>
/// Live float32 PCM ring-buffered voice bound to an <see cref="AudioMixer"/> for streaming decoded audio such as video soundtracks.
/// </summary>
public unsafe class AudioPcmVoice : IDisposable
{
    private readonly Ma ma;
    private readonly int capacityFrames;
    private AudioPcmRingSource? ringSource;
    private MaSound* sound;
    private bool paused;

    /// <summary>Gets the source PCM sample rate in Hz (automatically resampled by the mixer).</summary>
    public int SampleRate => ringSource?.SampleRate ?? 0;

    /// <summary>Gets the interleaved channel count expected by <see cref="Write"/>.</summary>
    public int Channels => ringSource?.Channels ?? 0;

    /// <summary>Gets the ring buffer capacity in PCM frames.</summary>
    public int CapacityFrames => capacityFrames;

    /// <summary>Gets whether the voice is actively mixing audio.</summary>
    public bool IsPlaying => sound != null && ma.SoundIsPlaying(sound) && !ma.SoundAtEnd(sound);

    /// <summary>Gets whether the voice is currently paused.</summary>
    public bool IsPaused => paused;

    /// <summary>Gets whether the producer has signaled end-of-stream via <see cref="Complete"/>.</summary>
    public bool IsCompleted => ringSource?.IsCompleted ?? false;

    /// <summary>Gets the number of buffered frames currently waiting to be mixed.</summary>
    public int AvailableReadFrames => ringSource?.AvailableReadFrames ?? 0;

    /// <summary>Gets the remaining writable frame capacity in the ring buffer.</summary>
    public int AvailableWriteFrames => ringSource?.AvailableWriteFrames ?? 0;

    private AudioPcmVoice(Ma ma, AudioPcmRingSource ringSource, MaSound* sound, int capacityFrames)
    {
        this.ma = ma;
        this.ringSource = ringSource;
        this.sound = sound;
        this.capacityFrames = capacityFrames;
    }

    internal static bool TryCreate(
        Ma ma,
        MaEngine* engine,
        int sampleRate,
        int channels,
        int capacityFrames,
        AudioPlayOptions options,
        [NotNullWhen(true)] out AudioPcmVoice? voice,
        out string error)
    {
        voice = null;

        if (engine == null)
        {
            error = "Audio mixer is not open.";
            return false;
        }

        if (sampleRate <= 0)
            throw new ArgumentOutOfRangeException(nameof(sampleRate), "Sample rate must be positive.");

        if (channels <= 0)
            throw new ArgumentOutOfRangeException(nameof(channels), "Channel count must be positive.");

        if (capacityFrames <= 0)
            throw new ArgumentOutOfRangeException(nameof(capacityFrames), "Ring buffer capacity must be positive.");

        if (!AudioPcmRingSource.TryCreate(ma, sampleRate, channels, capacityFrames, out var ring, out error))
            return false;

        var sndConfig = ma.SoundConfigInit2(engine);
        sndConfig.PDataSource = ring.DataSourceAddress;
        var flags = MaSoundFlags.SoundFlagUnknownLength;

        if (!options.Spatialize)
            flags |= MaSoundFlags.SoundFlagNoSpatialization;

        sndConfig.Flags = (uint)flags;

        if (options.Bus != null && options.Bus.Handle != null)
            sndConfig.PInitialAttachment = (nint)options.Bus.Handle;

        var soundStorage = (MaSound*)NativeMemory.AllocZeroed((nuint)sizeof(MaSound));
        var result = ma.SoundInitEx(engine, &sndConfig, soundStorage);

        if (result != MaResult.Success)
        {
            NativeMemory.Free(soundStorage);
            ring.Dispose();
            error = AudioMixer.FormatError(result, "initialize live PCM voice");
            return false;
        }

        AudioVoiceOptions.ApplyPreStart(ma, soundStorage, options);
        result = ma.SoundStart(soundStorage);

        if (result != MaResult.Success)
        {
            ma.SoundUninit(soundStorage);
            NativeMemory.Free(soundStorage);
            ring.Dispose();
            error = AudioMixer.FormatError(result, "start live PCM voice");
            return false;
        }

        voice = new(ma, ring, soundStorage, capacityFrames);
        error = "";
        return true;
    }

    /// <summary>Writes interleaved float32 samples into the ring buffer and returns the number of PCM frames written.</summary>
    public int Write(ReadOnlySpan<float> interleavedSamples) => ringSource?.Write(interleavedSamples) ?? 0;

    /// <summary>Marks end-of-stream so playback finishes cleanly after all buffered frames are consumed.</summary>
    public void Complete() => ringSource?.Complete();

    /// <summary>Discards buffered frames and resets end-of-stream state.</summary>
    public void Clear() => ringSource?.Clear();

    /// <summary>Pauses or resumes playback.</summary>
    public void Pause(bool value)
    {
        if (sound == null || paused == value)
            return;

        var result = value ? ma.SoundStop(sound) : ma.SoundStart(sound);

        if (result != MaResult.Success)
            throw new InvalidDataException(AudioMixer.FormatError(result, value ? "pause PCM voice" : "resume PCM voice"));

        paused = value;
    }

    /// <summary>Sets linear playback gain.</summary>
    public void SetVolume(float volume)
    {
        if (sound != null)
            ma.SoundSetVolume(sound, volume);
    }

    /// <summary>Sets manual stereo pan in [-1, 1].</summary>
    public void SetPan(float pan)
    {
        if (sound != null)
            ma.SoundSetPan(sound, pan);
    }

    /// <summary>Sets playback pitch multiplier.</summary>
    public void SetPitch(float pitch)
    {
        if (sound != null)
            ma.SoundSetPitch(sound, pitch);
    }

    /// <summary>Sets the 3D world position of this voice.</summary>
    public void SetPosition(Vec3 position)
    {
        if (sound != null)
            ma.SoundSetPosition(sound, position.X, position.Y, position.Z);
    }

    /// <summary>Sets minimum and maximum attenuation distances for 3D spatialization.</summary>
    public void SetDistanceRange(float minDistance, float maxDistance)
    {
        if (sound == null)
            return;

        ma.SoundSetMinDistance(sound, minDistance);
        ma.SoundSetMaxDistance(sound, maxDistance);
    }

    /// <summary>Sets the distance attenuation curve for 3D spatialization.</summary>
    public void SetAttenuationModel(MaAttenuationModel model)
    {
        if (sound != null)
            ma.SoundSetAttenuationModel(sound, model);
    }

    /// <summary>Fades linear volume from <paramref name="startVolume"/> (-1 for current) over milliseconds.</summary>
    public void SetFade(float startVolume, float endVolume, ulong durationMilliseconds)
    {
        if (sound != null)
            ma.SoundSetFadeInMilliseconds(sound, startVolume, endVolume, durationMilliseconds);
    }

    /// <summary>Gets the current playback cursor position in seconds.</summary>
    public float GetCursorSeconds() => AudioVoiceOptions.GetCursorSeconds(ma, sound);

    /// <summary>Stops playback and frees the native sound before releasing the ring data source.</summary>
    public void Dispose()
    {
        paused = false;

        if (sound != null)
        {
            ma.SoundUninit(sound);
            NativeMemory.Free(sound);
            sound = null;
        }

        ringSource?.Dispose();
        ringSource = null;
    }
}
