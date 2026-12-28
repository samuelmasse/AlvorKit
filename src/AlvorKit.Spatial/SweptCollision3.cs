namespace AlvorKit;

/// <summary>Continuous swept sphere and capsule contact and depenetration tests against 3D triangles.</summary>
public static class SweptCollision3
{
    private const int MaxIterations = 16;
    private const float MinEpsilon = 1e-6f;
    private const float ContactEpsilon = 2e-5f;

    /// <summary>Computes the conservative axis-aligned bounding box of a swept capsule.</summary>
    public static Box3 SweptCapsuleBounds(Segment3 spine, float radius, Vec3 motion)
    {
        var box = Box3.CreateFromCorners(spine.Start, spine.End).Inflated(new(radius));
        return Box3.Union(box, box.Translated(motion)).Inflated(new(0.0001f));
    }

    /// <summary>Computes the conservative axis-aligned bounding box of a swept sphere.</summary>
    public static Box3 SweptSphereBounds(Vec3 center, float radius, Vec3 motion)
    {
        var half = new Vec3(radius);
        var box = new Box3(center - half, center + half);
        return Box3.Union(box, box.Translated(motion)).Inflated(new(0.0001f));
    }

    /// <summary>Sweeps a capsule spine along <paramref name="motion"/> against <paramref name="triangle"/>.</summary>
    public static bool CastCapsule(
        Triangle3 triangle,
        Segment3 spine,
        float radius,
        Vec3 motion,
        float maxFraction,
        out SweepHit3 hit)
    {
        var fraction = 0f;

        for (var i = 0; i < MaxIterations; i++)
        {
            var offset = motion * fraction;
            var line = new Segment3(spine.Start + offset, spine.End + offset);
            var separation = TriangleDepenetration3.CapsuleTriangleSeparation(triangle, line);
            var length = separation.Length;
            var normal = ResolveNormal(triangle, separation, length, motion);
            var approach = -Vec3.Dot(motion, normal);

            if (approach <= MinEpsilon)
                break;

            var gap = length - radius;

            if (gap <= ContactEpsilon)
            {
                hit = new(fraction, normal);
                return fraction < maxFraction;
            }

            fraction += gap / approach;

            if (fraction >= maxFraction)
                break;
        }

        hit = SweepHit3.Miss;
        return false;
    }

    /// <summary>Sweeps a sphere along <paramref name="motion"/> against <paramref name="triangle"/>.</summary>
    public static bool CastSphere(
        Triangle3 triangle,
        Vec3 center,
        float radius,
        Vec3 motion,
        float maxFraction,
        out SweepHit3 hit)
    {
        var fraction = 0f;

        for (var i = 0; i < MaxIterations; i++)
        {
            var current = center + (motion * fraction);
            var separation = current - triangle.ClosestPoint(current);
            var length = separation.Length;
            var normal = ResolveNormal(triangle, separation, length, motion);
            var approach = -Vec3.Dot(motion, normal);

            if (approach <= MinEpsilon)
                break;

            var gap = length - radius;

            if (gap <= ContactEpsilon)
            {
                hit = new(fraction, normal);
                return fraction < maxFraction;
            }

            fraction += gap / approach;

            if (fraction >= maxFraction)
                break;
        }

        hit = SweepHit3.Miss;
        return false;
    }

    /// <summary>Computes the shortest separation vector pushing an overlapping sphere out of <paramref name="triangle"/>.</summary>
    public static bool TryDepenetrateSphere(Triangle3 triangle, Vec3 center, float radius, out Vec3 pushout) =>
        TriangleDepenetration3.TryDepenetrateSphere(triangle, center, radius, out pushout);

    /// <summary>Computes a separation vector pushing an overlapping or piercing capsule out of <paramref name="triangle"/>.</summary>
    public static bool TryDepenetrateCapsule(Triangle3 triangle, Segment3 spine, float radius, out Vec3 pushout) =>
        TriangleDepenetration3.TryDepenetrateCapsule(triangle, spine, radius, out pushout);

    /// <summary>Iteratively resolves sphere overlap against <paramref name="triangles"/> using deepest-first projection.</summary>
    public static bool DepenetrateSphere(
        ReadOnlySpan<Triangle3> triangles,
        Vec3 center,
        float radius,
        int maxIterations,
        out Vec3 correction) =>
        TriangleDepenetration3.DepenetrateSphere(triangles, center, radius, maxIterations, out correction);

    /// <summary>Iteratively resolves capsule overlap against <paramref name="triangles"/> using deepest-first projection.</summary>
    public static bool DepenetrateCapsule(
        ReadOnlySpan<Triangle3> triangles,
        Segment3 spine,
        float radius,
        int maxIterations,
        out Vec3 correction) =>
        TriangleDepenetration3.DepenetrateCapsule(triangles, spine, radius, maxIterations, out correction);

    private static Vec3 ResolveNormal(Triangle3 triangle, Vec3 separation, float length, Vec3 motion)
    {
        if (length > MinEpsilon)
            return separation / length;

        var normal = triangle.Normal;
        return Vec3.Dot(motion, normal) > 0f ? -normal : normal;
    }
}
