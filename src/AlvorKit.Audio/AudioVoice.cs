namespace AlvorKit;

/// <summary>A reusable playback voice bound to an <see cref="AudioMixer"/> with streaming, 3D spatialization, fades, and pan.</summary>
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

        if (!AudioVoiceOptions.TryStartPath(ma, engine, files, registeredName, options, out sound, out error))
        {
            Stop();
            return false;
        }

        return true;
    }

    /// <summary>Attempts to start streaming encoded audio bytes in memory (WAV, MP3, OGG, FLAC).</summary>
    public bool TryPlayMemory(ReadOnlyMemory<byte> data, string extension, AudioPlayOptions options, out string error) =>
        TryPlay(MemoryPcmStream.Opener(data), extension, options, out error);

    /// <summary>Attempts to start streaming an external audio file from disk (WAV, MP3, OGG, FLAC).</summary>
    public bool TryPlayFile(string path, AudioPlayOptions options, out string error)
    {
        Stop();

        if (engine == null)
        {
            error = "Audio mixer is not open.";
            return false;
        }

        if (string.IsNullOrWhiteSpace(path))
        {
            error = "Audio file path cannot be empty.";
            return false;
        }

        if (!File.Exists(path))
        {
            error = $"Audio file '{path}' was not found.";
            return false;
        }

        var fullPath = Path.GetFullPath(path);
        var extension = Path.GetExtension(fullPath);

        if (string.IsNullOrWhiteSpace(extension))
        {
            error = $"Audio file '{path}' must have a file extension.";
            return false;
        }

        return TryPlay(FilePcmStream.Opener(fullPath), extension, options, out error);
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

    /// <summary>Sets the distance attenuation curve for 3D spatialization.</summary>
    public void SetAttenuationModel(MaAttenuationModel model)
    {
        if (sound != null)
            ma.SoundSetAttenuationModel(sound, model);
    }

    /// <summary>Gets the current playback cursor position in seconds, or 0 when stopped.</summary>
    public float GetCursorSeconds() => AudioVoiceOptions.GetCursorSeconds(ma, sound);

    /// <summary>
    /// Fades the voice fade multiplier (applied atop base volume) from <paramref name="startVolume"/> (-1 for current)
    /// over milliseconds.
    /// </summary>
    public void SetFade(float startVolume, float endVolume, ulong durationMilliseconds)
    {
        if (sound != null)
            ma.SoundSetFadeInMilliseconds(sound, startVolume, endVolume, durationMilliseconds);
    }

    /// <summary>Fades linear volume from the current level to <paramref name="endVolume"/> over milliseconds.</summary>
    public void SetFade(float endVolume, ulong durationMilliseconds) => SetFade(-1f, endVolume, durationMilliseconds);

    /// <summary>Fades linear volume from <paramref name="startVolume"/> (-1 for current) over PCM frames.</summary>
    public void SetFadeFrames(float startVolume, float endVolume, ulong durationFrames)
    {
        if (sound != null)
            ma.SoundSetFadeInPcmFrames(sound, startVolume, endVolume, durationFrames);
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
}
