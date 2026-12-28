namespace AlvorKit;

/// <summary>Zero-allocation collision world contract consumed by <see cref="KinematicSlide3"/>.</summary>
public interface IKinematicCapsuleCollider3
{
    /// <summary>Sweeps a capsule spine along <paramref name="motion"/> and returns the earliest contact, if any.</summary>
    bool SweepCapsule(Segment3 spine, float radius, Vec3 motion, out SweepHit3 hit);

    /// <summary>Computes a separation vector resolving static overlap for a capsule at <paramref name="spine"/>.</summary>
    bool DepenetrateCapsule(Segment3 spine, float radius, out Vec3 correction);
}
