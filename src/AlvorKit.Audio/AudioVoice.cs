namespace AlvorKit;

/// <summary>A reusable playback voice bound to an <see cref="AudioMixer"/> with streaming, 3D spatialization, and pan.</summary>
public unsafe class AudioVoice : IDisposable
{
    private readonly Ma ma;
    private readonly MaEngine* engine;
    private readonly AudioVfs files;
    private MaSound* sound;
    private string? registeredName;
    private bool paused;

    /// <summary>Gets whether the voice is actively playing audio.</summary>
    public bool IsPlaying => sound != null && ma.SoundIsPlaying(sound) && !ma.SoundAtEnd(sound);

    /// <summary>Gets whether the voice is currently paused.</summary>
    public bool IsPaused => paused;

    /// <summary>Gets whether the voice is either playing or paused and cannot be reassigned.</summary>
    public bool IsBusy => paused || IsPlaying;

    internal AudioVoice(Ma ma, MaEngine* engine, AudioVfs files)
    {
        this.ma = ma;
        this.engine = engine;
        this.files = files;
    }

    /// <summary>Starts streaming from <paramref name="opener"/> or throws on failure.</summary>
    public void Play(PcmStreamOpener opener, AudioPlayOptions options) => Play(opener, ".wav", options);

    /// <summary>Starts streaming from <paramref name="opener"/> with <paramref name="extension"/> or throws on failure.</summary>
    public void Play(PcmStreamOpener opener, string extension, AudioPlayOptions options)
    {
        if (!TryPlay(opener, extension, options, out var error))
            throw new InvalidDataException(error);
    }

    /// <summary>Attempts to start streaming from <paramref name="opener"/> without throwing.</summary>
    public bool TryPlay(PcmStreamOpener opener, AudioPlayOptions options, out string error) =>
        TryPlay(opener, ".wav", options, out error);

    /// <summary>Attempts to start streaming from <paramref name="opener"/> with <paramref name="extension"/>.</summary>
    public bool TryPlay(PcmStreamOpener opener, string extension, AudioPlayOptions options, out string error)
    {
        Stop();
        registeredName = files.Register(opener, extension);
        return TryStartPath(registeredName, options, out error);
    }

    /// <summary>Attempts to start streaming encoded audio bytes in memory (WAV, MP3, OGG, FLAC).</summary>
    public bool TryPlayMemory(ReadOnlyMemory<byte> data, string extension, AudioPlayOptions options, out string error) =>
        TryPlay(MemoryPcmStream.Opener(data), extension, options, out error);

    /// <summary>Attempts to start streaming an audio file path directly through miniaudio.</summary>
    public bool TryPlayFile(string path, AudioPlayOptions options, out string error)
    {
        Stop();
        return TryStartPath(path, options, out error);
    }

    /// <summary>Pauses or resumes playback, throwing on backend failure.</summary>
    public void Pause(bool value)
    {
        if (!TryPause(value, out var error))
            throw new InvalidDataException(error);
    }

    /// <summary>Attempts to pause or resume playback without throwing.</summary>
    public bool TryPause(bool value, out string error)
    {
        if (sound == null || paused == value || (value && !IsPlaying))
        {
            error = "";
            return true;
        }

        var result = value ? ma.SoundStop(sound) : ma.SoundStart(sound);

        if (result != MaResult.Success)
        {
            error = AudioMixer.FormatError(result, value ? "pause voice" : "resume voice");
            return false;
        }

        paused = value;
        error = "";
        return true;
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

    /// <summary>Enables or disables miniaudio 3D spatialization on this voice.</summary>
    public void SetSpatial(bool enabled)
    {
        if (sound != null)
            ma.SoundSetSpatializationEnabled(sound, enabled);
    }

    /// <summary>Sets the 3D world position of this voice.</summary>
    public void SetPosition(Vec3 position)
    {
        if (sound != null)
            ma.SoundSetPosition(sound, position.X, position.Y, position.Z);
    }

    /// <summary>Sets the 3D facing direction of this voice.</summary>
    public void SetDirection(Vec3 direction)
    {
        if (sound != null)
            ma.SoundSetDirection(sound, direction.X, direction.Y, direction.Z);
    }

    /// <summary>Sets the 3D velocity of this voice for Doppler effects.</summary>
    public void SetVelocity(Vec3 velocity)
    {
        if (sound != null)
            ma.SoundSetVelocity(sound, velocity.X, velocity.Y, velocity.Z);
    }

    /// <summary>Sets minimum and maximum attenuation distances for 3D spatialization.</summary>
    public void SetDistanceRange(float minDistance, float maxDistance)
    {
        if (sound == null)
            return;

        ma.SoundSetMinDistance(sound, minDistance);
        ma.SoundSetMaxDistance(sound, maxDistance);
    }

    /// <summary>Sets attenuation rolloff factor for 3D spatialization.</summary>
    public void SetRolloff(float rolloff)
    {
        if (sound != null)
            ma.SoundSetRolloff(sound, rolloff);
    }

    /// <summary>Stops playback and releases the native sound handle and registered VFS entry.</summary>
    public void Stop()
    {
        paused = false;

        if (sound != null)
        {
            ma.SoundUninit(sound);
            NativeMemory.Free(sound);
            sound = null;
        }

        if (registeredName != null)
        {
            files.Remove(registeredName);
            registeredName = null;
        }
    }

    /// <summary>Stops the voice and frees its native handle idempotently.</summary>
    public void Dispose() => Stop();

    private bool TryStartPath(string pathText, AudioPlayOptions options, out string error)
    {
        if (engine == null)
        {
            Stop();
            error = "Audio mixer is not open.";
            return false;
        }

        var config = ma.SoundConfigInit2(engine);
        var flags = MaSoundFlags.SoundFlagStream;

        if (!options.Spatialize)
            flags |= MaSoundFlags.SoundFlagNoSpatialization;

        if (options.Loop)
            flags |= MaSoundFlags.SoundFlagLooping;

        config.Flags = (uint)flags;

        if (options.Bus != null && options.Bus.Handle != null)
            config.PInitialAttachment = (nint)options.Bus.Handle;

        if (options.Loop)
        {
            if (options.LoopStartFrame > 0)
                config.LoopPointBegInPCMFrames = (ulong)options.LoopStartFrame;

            if (options.RangeEndFrame > 0)
                config.LoopPointEndInPCMFrames = (ulong)options.RangeEndFrame;
        }
        else if (options.RangeEndFrame > 0)
            config.RangeEndInPCMFrames = (ulong)options.RangeEndFrame;

        var path = Marshal.StringToCoTaskMemUTF8(pathText);
        config.PFilePath = path;
        var storage = (MaSound*)NativeMemory.AllocZeroed((nuint)sizeof(MaSound));
        var result = ma.SoundInitEx(engine, &config, storage);
        Marshal.FreeCoTaskMem(path);

        if (result != MaResult.Success)
        {
            NativeMemory.Free(storage);
            Stop();
            error = files.Failure ?? AudioMixer.FormatError(result, "open audio stream");
            return false;
        }

        sound = storage;
        ma.SoundSetVolume(sound, options.Volume);

        if (!options.Spatialize && options.Pan != 0f)
            ma.SoundSetPan(sound, options.Pan);

        if (options.Pitch != 1f)
            ma.SoundSetPitch(sound, options.Pitch);

        result = ma.SoundStart(sound);

        if (result != MaResult.Success)
        {
            Stop();
            error = AudioMixer.FormatError(result, "start audio stream");
            return false;
        }

        error = "";
        return true;
    }
}
