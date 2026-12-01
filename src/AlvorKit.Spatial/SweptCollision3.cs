namespace AlvorKit;

/// <summary>Continuous swept sphere and capsule contact tests against convex 3D triangles.</summary>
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
            var separation = CapsuleTriangleSeparation(triangle, line);
            var length = separation.Length;
            var normal = length > MinEpsilon ? separation / length : triangle.Normal;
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
            var normal = length > MinEpsilon ? separation / length : triangle.Normal;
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

    private static Vec3 CapsuleTriangleSeparation(Triangle3 triangle, Segment3 spine)
    {
        var nearest = spine.Start - triangle.ClosestPoint(spine.Start);
        KeepShortest(ref nearest, spine.End - triangle.ClosestPoint(spine.End));
        KeepSegmentEdge(spine, triangle.A, triangle.B, ref nearest);
        KeepSegmentEdge(spine, triangle.B, triangle.C, ref nearest);
        KeepSegmentEdge(spine, triangle.C, triangle.A, ref nearest);
        return nearest;
    }

    private static void KeepSegmentEdge(Segment3 spine, Vec3 a, Vec3 b, ref Vec3 nearest)
    {
        var (onSpine, onEdge) = spine.ClosestPoints(new(a, b));
        KeepShortest(ref nearest, onSpine - onEdge);
    }

    private static void KeepShortest(ref Vec3 nearest, Vec3 candidate)
    {
        if (candidate.LengthSquared < nearest.LengthSquared)
            nearest = candidate;
    }
}
