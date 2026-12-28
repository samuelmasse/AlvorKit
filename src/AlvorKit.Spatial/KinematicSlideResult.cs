namespace AlvorKit;

/// <summary>Outcome of one <see cref="KinematicSlide3"/> move-and-slide step.</summary>
/// <param name="Displacement">Total translation applied to the starting capsule spine.</param>
/// <param name="SlideVelocity">Remaining clipped motion vector after sliding along contacted planes.</param>
/// <param name="GroundNormal">Normal of the walkable floor surface contacted during the move, or zero when ungrounded.</param>
/// <param name="Grounded">Whether the capsule contacted a walkable floor surface.</param>
/// <param name="SteppedUp">Whether the move succeeded by stepping up onto an elevated walkable surface.</param>
/// <param name="HitWall">Whether the capsule hit a non-walkable wall or steep slope.</param>
/// <param name="HitCeiling">Whether the capsule hit an overhead ceiling surface.</param>
public readonly record struct KinematicSlideResult(
    Vec3 Displacement,
    Vec3 SlideVelocity,
    Vec3 GroundNormal,
    bool Grounded,
    bool SteppedUp,
    bool HitWall,
    bool HitCeiling);
