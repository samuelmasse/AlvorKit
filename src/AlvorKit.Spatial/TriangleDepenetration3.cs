namespace AlvorKit;

/// <summary>Static sphere and capsule overlap separation against single triangles and triangle spans.</summary>
internal static class TriangleDepenetration3
{
    private const float MinEpsilon = 1e-6f;

    /// <summary>Computes the shortest separation vector pushing an overlapping sphere out of <paramref name="triangle"/>.</summary>
    internal static bool TryDepenetrateSphere(Triangle3 triangle, Vec3 center, float radius, out Vec3 pushout)
    {
        if (triangle.IsDegenerate)
        {
            pushout = Vec3.Zero;
            return false;
        }

        var delta = center - triangle.ClosestPoint(center);
        var distSq = delta.LengthSquared;

        if (distSq >= radius * radius)
        {
            pushout = Vec3.Zero;
            return false;
        }

        if (distSq > MinEpsilon * MinEpsilon)
        {
            var dist = MathF.Sqrt(distSq);
            pushout = (delta / dist) * (radius - dist);
            return true;
        }

        pushout = triangle.Normal * radius;
        return true;
    }

    /// <summary>Computes a separation vector pushing an overlapping or piercing capsule out of <paramref name="triangle"/>.</summary>
    internal static bool TryDepenetrateCapsule(Triangle3 triangle, Segment3 spine, float radius, out Vec3 pushout)
    {
        if (!triangle.TryGetPlane(out var plane))
        {
            pushout = Vec3.Zero;
            return false;
        }

        if (spine.TryIntersect(plane, out var t) && triangle.Contains(spine.PointAt(t)))
        {
            var triNormal = plane.Normal;
            var dStart = Vec3.Dot(spine.Start - triangle.A, triNormal);
            var dEnd = Vec3.Dot(spine.End - triangle.A, triNormal);
            var mid = (dStart + dEnd) * 0.5f;

            if (mid >= 0f)
                pushout = triNormal * (radius - MathF.Min(dStart, dEnd));
            else pushout = -triNormal * (radius + MathF.Max(dStart, dEnd));

            return true;
        }

        var delta = CapsuleTriangleBoundarySeparation(triangle, spine);
        var distSq = delta.LengthSquared;

        if (distSq >= radius * radius)
        {
            pushout = Vec3.Zero;
            return false;
        }

        if (distSq > MinEpsilon * MinEpsilon)
        {
            var dist = MathF.Sqrt(distSq);
            pushout = (delta / dist) * (radius - dist);
            return true;
        }

        pushout = plane.Normal * radius;
        return true;
    }

    /// <summary>Iteratively resolves sphere overlap against <paramref name="triangles"/> using deepest-first projection.</summary>
    internal static bool DepenetrateSphere(
        ReadOnlySpan<Triangle3> triangles,
        Vec3 center,
        float radius,
        int maxIterations,
        out Vec3 correction)
    {
        correction = Vec3.Zero;
        var current = center;

        for (var iter = 0; iter < maxIterations; iter++)
        {
            var deepest = Vec3.Zero;
            var deepestSq = 0f;

            for (var i = 0; i < triangles.Length; i++)
            {
                if (TryDepenetrateSphere(triangles[i], current, radius, out var push) && push.LengthSquared > deepestSq)
                {
                    deepest = push;
                    deepestSq = push.LengthSquared;
                }
            }

            if (deepestSq <= MinEpsilon * MinEpsilon)
                break;

            current += deepest;
            correction += deepest;
        }

        return correction.LengthSquared > MinEpsilon * MinEpsilon;
    }

    /// <summary>Iteratively resolves capsule overlap against <paramref name="triangles"/> using deepest-first projection.</summary>
    internal static bool DepenetrateCapsule(
        ReadOnlySpan<Triangle3> triangles,
        Segment3 spine,
        float radius,
        int maxIterations,
        out Vec3 correction)
    {
        correction = Vec3.Zero;
        var current = spine;

        for (var iter = 0; iter < maxIterations; iter++)
        {
            var deepest = Vec3.Zero;
            var deepestSq = 0f;

            for (var i = 0; i < triangles.Length; i++)
            {
                if (TryDepenetrateCapsule(triangles[i], current, radius, out var push) && push.LengthSquared > deepestSq)
                {
                    deepest = push;
                    deepestSq = push.LengthSquared;
                }
            }

            if (deepestSq <= MinEpsilon * MinEpsilon)
                break;

            current = new(current.Start + deepest, current.End + deepest);
            correction += deepest;
        }

        return correction.LengthSquared > MinEpsilon * MinEpsilon;
    }

    /// <summary>Returns the shortest separation vector between <paramref name="spine"/> and <paramref name="triangle"/>.</summary>
    internal static Vec3 CapsuleTriangleSeparation(Triangle3 triangle, Segment3 spine)
    {
        if (triangle.TryGetPlane(out var plane) && spine.TryIntersect(plane, out var t) && triangle.Contains(spine.PointAt(t)))
            return Vec3.Zero;

        return CapsuleTriangleBoundarySeparation(triangle, spine);
    }

    private static Vec3 CapsuleTriangleBoundarySeparation(Triangle3 triangle, Segment3 spine)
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
