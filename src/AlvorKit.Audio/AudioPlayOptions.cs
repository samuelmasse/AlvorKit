namespace AlvorKit;

/// <summary>Playback configuration for starting an <see cref="AudioVoice"/>.</summary>
/// <param name="Volume">Linear gain multiplier.</param>
/// <param name="Pan">Manual stereo pan in [-1, 1] when spatialization is disabled.</param>
/// <param name="Pitch">Playback pitch ratio (1 for natural rate).</param>
/// <param name="Loop">Whether playback loops continuously.</param>
/// <param name="LoopStartFrame">Loop start point in source PCM frames when <paramref name="Loop"/> is true.</param>
/// <param name="RangeEndFrame">End frame in source PCM frames: loop end when looping, else stop frame (0 for end).</param>
/// <param name="Spatialize">Whether miniaudio 3D spatialization is enabled for this voice.</param>
/// <param name="Bus">Optional <see cref="AudioBus"/> group to route this voice through.</param>
public readonly record struct AudioPlayOptions(
    float Volume,
    float Pan,
    float Pitch,
    bool Loop,
    long LoopStartFrame,
    long RangeEndFrame,
    bool Spatialize,
    AudioBus? Bus)
{
    /// <summary>Creates non-spatial streaming options for a full one-shot cue.</summary>
    public static AudioPlayOptions OneShot(float volume) => OneShot(volume, 0);

    /// <summary>Creates non-spatial streaming options for a one-shot cue with explicit frame length.</summary>
    public static AudioPlayOptions OneShot(float volume, long rangeEndFrame) =>
        new(volume, 0f, 1f, false, 0, rangeEndFrame, false, null);

    /// <summary>Creates non-spatial streaming options for a looping cue with a loop start frame.</summary>
    public static AudioPlayOptions Looping(float volume, long loopStartFrame) =>
        new(volume, 0f, 1f, true, loopStartFrame, 0, false, null);

    /// <summary>Creates 3D-spatialized streaming options for a one-shot cue.</summary>
    public static AudioPlayOptions Spatial(float volume, long rangeEndFrame) =>
        new(volume, 0f, 1f, false, 0, rangeEndFrame, true, null);
}
