namespace AlvorKit;

/// <summary>Playback configuration for starting an <see cref="AudioVoice"/> or <see cref="AudioPcmVoice"/>.</summary>
/// <param name="Volume">Linear gain multiplier.</param>
/// <param name="Pan">Manual stereo pan in [-1, 1] when spatialization is disabled.</param>
/// <param name="Pitch">Playback pitch ratio (1 for natural rate).</param>
/// <param name="Loop">Whether playback loops continuously.</param>
/// <param name="LoopStartFrame">Loop start point in source PCM frames when <paramref name="Loop"/> is true.</param>
/// <param name="RangeEndFrame">End frame in source PCM frames: loop end when looping, else stop frame (0 for end).</param>
/// <param name="SpatialOptions">Optional initial 3D spatialization parameters; non-null enables 3D spatialization before start.</param>
/// <param name="Bus">Optional <see cref="AudioBus"/> group to route this voice through.</param>
public readonly record struct AudioPlayOptions(
    float Volume,
    float Pan,
    float Pitch,
    bool Loop,
    long LoopStartFrame,
    long RangeEndFrame,
    AudioSpatialOptions? SpatialOptions,
    AudioBus? Bus)
{
    /// <summary>Gets whether miniaudio 3D spatialization is enabled for this voice.</summary>
    public bool Spatialize => SpatialOptions.HasValue;

    /// <summary>Creates non-spatial streaming options for a full one-shot cue.</summary>
    public static AudioPlayOptions OneShot(float volume) => OneShot(volume, 0);

    /// <summary>Creates non-spatial streaming options for a one-shot cue with explicit frame length.</summary>
    public static AudioPlayOptions OneShot(float volume, long rangeEndFrame) =>
        new(volume, 0f, 1f, false, 0, rangeEndFrame, null, null);

    /// <summary>Creates non-spatial streaming options for a looping cue with a loop start frame.</summary>
    public static AudioPlayOptions Looping(float volume, long loopStartFrame) =>
        new(volume, 0f, 1f, true, loopStartFrame, 0, null, null);

    /// <summary>Creates 3D-spatialized streaming options for a one-shot cue with default attenuation at the origin.</summary>
    public static AudioPlayOptions Spatial(float volume, long rangeEndFrame) =>
        Spatial(volume, rangeEndFrame, AudioSpatialOptions.At(Vec3.Zero, 1f, float.MaxValue));

    /// <summary>Creates 3D-spatialized streaming options with pre-start 3D pose and attenuation.</summary>
    public static AudioPlayOptions Spatial(float volume, AudioSpatialOptions spatial) =>
        Spatial(volume, 0, spatial);

    /// <summary>Creates 3D-spatialized streaming options with explicit frame length and pre-start 3D pose.</summary>
    public static AudioPlayOptions Spatial(float volume, long rangeEndFrame, AudioSpatialOptions spatial) =>
        new(volume, 0f, 1f, false, 0, rangeEndFrame, spatial, null);

    /// <summary>Creates 3D-spatialized streaming options with explicit initial position, distance range, and rolloff.</summary>
    public static AudioPlayOptions Spatial(
        float volume,
        Vec3 initialPosition,
        float minDistance,
        float maxDistance,
        float rolloff) =>
        Spatial(volume, 0, AudioSpatialOptions.At(initialPosition, minDistance, maxDistance, rolloff));
}
