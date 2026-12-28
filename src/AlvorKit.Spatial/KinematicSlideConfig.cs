namespace AlvorKit;

/// <summary>Configuration governing slope clamping, stair step-up, and slide iteration budgets for <see cref="KinematicSlide3"/>.</summary>
/// <param name="Up">Unit world up vector defining vertical step-up and walkable slope classification.</param>
/// <param name="MaxSlopeCosine">Minimum dot product with <paramref name="Up"/> required for a surface to be walkable.</param>
/// <param name="StepHeight">Maximum vertical step height climbed automatically when encountering a wall (0 disables step-up).</param>
/// <param name="SkinWidth">Small surface clearance maintained after each contact to prevent immediate re-penetration.</param>
/// <param name="MaxSlideIterations">Maximum number of sweep-and-slide substeps executed per move.</param>
/// <param name="MaxDepenetrationIterations">Maximum iterative depenetration passes used by built-in triangle colliders.</param>
public readonly record struct KinematicSlideConfig(
    Vec3 Up,
    float MaxSlopeCosine,
    float StepHeight,
    float SkinWidth,
    int MaxSlideIterations,
    int MaxDepenetrationIterations)
{
    /// <summary>Creates a configuration for <paramref name="up"/> with a 45-degree slope limit and step-up disabled.</summary>
    public static KinematicSlideConfig Default(Vec3 up) => Create(up, MathF.PI * 0.25f, 0f);

    /// <summary>Creates a configuration with explicit <paramref name="up"/> axis, max slope angle in radians, and step height.</summary>
    public static KinematicSlideConfig Create(Vec3 up, float maxSlopeRadians, float stepHeight) =>
        new(up.NormalizedOr(Vec3.UnitZ), MathF.Cos(maxSlopeRadians), stepHeight, 0.002f, 4, 4);
}
