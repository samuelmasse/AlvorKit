namespace AlvorKit;

/// <summary>Zero-allocation triangle-span and <see cref="Bvh3{T}"/> collider adapters for <see cref="KinematicSlide3"/>.</summary>
internal readonly ref struct TriangleSpanCapsuleCollider3(ReadOnlySpan<Triangle3> triangles, int maxDepenetrationIterations)
    : IKinematicCapsuleCollider3
{
    private readonly ReadOnlySpan<Triangle3> triangles = triangles;
    private readonly int maxDepenetrationIterations = maxDepenetrationIterations;

    public readonly bool SweepCapsule(Segment3 spine, float radius, Vec3 motion, out SweepHit3 hit)
    {
        var best = SweepHit3.Miss;

        for (var i = 0; i < triangles.Length; i++)
        {
            if (SweptCollision3.CastCapsule(triangles[i], spine, radius, motion, best.Fraction, out var candidate))
                best = candidate;
        }

        hit = best;
        return best.Hit;
    }

    public readonly bool DepenetrateCapsule(Segment3 spine, float radius, out Vec3 correction) =>
        SweptCollision3.DepenetrateCapsule(triangles, spine, radius, maxDepenetrationIterations, out correction);
}

/// <summary>Zero-allocation <see cref="Bvh3{T}"/> triangle collider adapter for <see cref="KinematicSlide3"/>.</summary>
internal readonly struct Bvh3TriangleCapsuleCollider3(Bvh3<Triangle3> bvh, int maxDepenetrationIterations)
    : IKinematicCapsuleCollider3
{
    private readonly Bvh3<Triangle3> bvh = bvh;
    private readonly int maxDepenetrationIterations = maxDepenetrationIterations;

    public readonly bool SweepCapsule(Segment3 spine, float radius, Vec3 motion, out SweepHit3 hit)
    {
        var bounds = SweptCollision3.SweptCapsuleBounds(spine, radius, motion);
        var visitor = new Bvh3SweepCapsuleVisitor(spine, radius, motion);
        bvh.Query(bounds, ref visitor);
        hit = visitor.Best;
        return visitor.Best.Hit;
    }

    public readonly bool DepenetrateCapsule(Segment3 spine, float radius, out Vec3 correction) =>
        KinematicSlide3.DepenetrateCapsule(bvh, spine, radius, maxDepenetrationIterations, out correction);
}

/// <summary>BVH leaf visitor sweeping a capsule against indexed triangles.</summary>
internal struct Bvh3SweepCapsuleVisitor(Segment3 spine, float radius, Vec3 motion) : IBvh3Visitor<Triangle3>
{
    private readonly Segment3 spine = spine;
    private readonly float radius = radius;
    private readonly Vec3 motion = motion;
    private SweepHit3 best = SweepHit3.Miss;

    internal readonly SweepHit3 Best => best;

    public void Visit(in Bvh3Item<Triangle3> item)
    {
        if (SweptCollision3.CastCapsule(item.Value, spine, radius, motion, best.Fraction, out var hit))
            best = hit;
    }
}

/// <summary>BVH leaf visitor finding the deepest capsule overlap across indexed triangles.</summary>
internal struct Bvh3DepenetrateCapsuleVisitor(Segment3 spine, float radius) : IBvh3Visitor<Triangle3>
{
    private readonly Segment3 spine = spine;
    private readonly float radius = radius;
    private Vec3 deepest;
    private float deepestSq;

    internal readonly Vec3 Deepest => deepest;
    internal readonly float DeepestSq => deepestSq;

    public void Visit(in Bvh3Item<Triangle3> item)
    {
        if (SweptCollision3.TryDepenetrateCapsule(item.Value, spine, radius, out var push) && push.LengthSquared > deepestSq)
        {
            deepest = push;
            deepestSq = push.LengthSquared;
        }
    }
}

/// <summary>BVH leaf visitor finding the deepest sphere overlap across indexed triangles.</summary>
internal struct Bvh3DepenetrateSphereVisitor(Vec3 center, float radius) : IBvh3Visitor<Triangle3>
{
    private readonly Vec3 center = center;
    private readonly float radius = radius;
    private Vec3 deepest;
    private float deepestSq;

    internal readonly Vec3 Deepest => deepest;
    internal readonly float DeepestSq => deepestSq;

    public void Visit(in Bvh3Item<Triangle3> item)
    {
        if (SweptCollision3.TryDepenetrateSphere(item.Value, center, radius, out var push) && push.LengthSquared > deepestSq)
        {
            deepest = push;
            deepestSq = push.LengthSquared;
        }
    }
}
