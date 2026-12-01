namespace AlvorKit;

/// <summary>Sub-mix bus backed by a miniaudio sound group (<c>ma_sound_group</c>).</summary>
public unsafe class AudioBus : IDisposable
{
    private readonly Ma ma;
    private MaSound* group;

    internal MaSound* Handle => group;

    /// <summary>Gets whether the underlying native sound group is initialized.</summary>
    public bool IsOpen => group != null;

    internal AudioBus(Ma ma, MaSound* group)
    {
        this.ma = ma;
        this.group = group;
    }

    /// <summary>Sets linear bus volume.</summary>
    public void SetVolume(float volume)
    {
        if (group != null)
            ma.SoundGroupSetVolume(group, volume);
    }

    /// <summary>Gets linear bus volume.</summary>
    public float GetVolume() => group != null ? ma.SoundGroupGetVolume(group) : 0f;

    /// <summary>Sets stereo pan in [-1, 1] for the bus.</summary>
    public void SetPan(float pan)
    {
        if (group != null)
            ma.SoundGroupSetPan(group, pan);
    }

    /// <summary>Sets pitch multiplier for voices routed through this bus.</summary>
    public void SetPitch(float pitch)
    {
        if (group != null)
            ma.SoundGroupSetPitch(group, pitch);
    }

    /// <summary>Starts or resumes mixing on this bus.</summary>
    public void Start()
    {
        if (group != null)
            ma.SoundGroupStart(group);
    }

    /// <summary>Stops mixing on this bus.</summary>
    public void Stop()
    {
        if (group != null)
            ma.SoundGroupStop(group);
    }

    /// <summary>Uninitializes and frees the native sound group idempotently.</summary>
    public void Dispose()
    {
        if (group == null)
            return;

        ma.SoundGroupUninit(group);
        NativeMemory.Free(group);
        group = null;
    }
}
