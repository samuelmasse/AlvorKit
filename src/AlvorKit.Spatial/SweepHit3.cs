namespace AlvorKit;

/// <summary>Result of a continuous swept collision query along a motion vector.</summary>
/// <param name="Fraction">Normalized travel fraction in [0, 1]; 1 indicates no contact.</param>
/// <param name="Normal">Unit surface contact normal pointing out of the impacted geometry.</param>
public readonly record struct SweepHit3(float Fraction, Vec3 Normal)
{
    /// <summary>Sentinel result representing no collision across the full motion interval.</summary>
    public static SweepHit3 Miss => new(1f, Vec3.Zero);

    /// <summary>Gets whether contact occurred before the end of the sweep.</summary>
    public bool Hit => Fraction < 1f;
}
