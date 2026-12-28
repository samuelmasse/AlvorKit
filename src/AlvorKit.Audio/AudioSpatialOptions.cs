namespace AlvorKit;

/// <summary>Initial 3D spatialization parameters applied before a voice starts mixing to avoid origin pops on frame 0.</summary>
/// <param name="InitialPosition">Initial 3D world-space position of the sound source.</param>
/// <param name="MinDistance">Distance within which the sound plays at full gain.</param>
/// <param name="MaxDistance">Distance beyond which attenuation stops or reaches minimum gain.</param>
/// <param name="Rolloff">Distance attenuation rolloff factor.</param>
/// <param name="AttenuationModel">Distance attenuation curve applied by miniaudio.</param>
public readonly record struct AudioSpatialOptions(
    Vec3 InitialPosition,
    float MinDistance,
    float MaxDistance,
    float Rolloff,
    MaAttenuationModel AttenuationModel)
{
    /// <summary>Creates spatial options at <paramref name="initialPosition"/> with standard inverse distance attenuation.</summary>
    public static AudioSpatialOptions At(Vec3 initialPosition, float minDistance, float maxDistance) =>
        new(initialPosition, minDistance, maxDistance, 1f, MaAttenuationModel.AttenuationModelInverse);

    /// <summary>Creates spatial options at <paramref name="initialPosition"/> with explicit distance range and rolloff.</summary>
    public static AudioSpatialOptions At(Vec3 initialPosition, float minDistance, float maxDistance, float rolloff) =>
        new(initialPosition, minDistance, maxDistance, rolloff, MaAttenuationModel.AttenuationModelInverse);
}
