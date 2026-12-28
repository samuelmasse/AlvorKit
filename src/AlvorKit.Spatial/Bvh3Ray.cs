namespace AlvorKit;

/// <summary>NaN-safe ray-AABB slab intersection helpers used by <see cref="Bvh3{T}"/>.</summary>
internal static class Bvh3Ray
{
    /// <summary>Precomputes per-axis reciprocal ray direction components with zero preserved for axis-parallel rays.</summary>
    internal static Vec3 Reciprocal(Vec3 direction) => new(
        direction.X != 0f ? 1f / direction.X : 0f,
        direction.Y != 0f ? 1f / direction.Y : 0f,
        direction.Z != 0f ? 1f / direction.Z : 0f);

    /// <summary>Tests a ray against an axis-aligned box over [0, <paramref name="maxDistance"/>] and outputs its entry parameter.</summary>
    internal static bool TryIntersectBox(
        Ray3 ray,
        Vec3 invDirection,
        Box3 box,
        float maxDistance,
        out float entryDistance)
    {
        var tMin = 0f;
        var tMax = maxDistance;

        if (!ClipAxis(ray.Origin.X, ray.Direction.X, invDirection.X, box.Min.X, box.Max.X, ref tMin, ref tMax)
            || !ClipAxis(ray.Origin.Y, ray.Direction.Y, invDirection.Y, box.Min.Y, box.Max.Y, ref tMin, ref tMax)
            || !ClipAxis(ray.Origin.Z, ray.Direction.Z, invDirection.Z, box.Min.Z, box.Max.Z, ref tMin, ref tMax))
        {
            entryDistance = 0f;
            return false;
        }

        entryDistance = tMin;
        return true;
    }

    private static bool ClipAxis(
        float origin,
        float direction,
        float invDirection,
        float min,
        float max,
        ref float tMin,
        ref float tMax)
    {
        if (direction == 0f)
            return origin >= min && origin <= max;

        var t0 = (min - origin) * invDirection;
        var t1 = (max - origin) * invDirection;

        if (t0 > t1)
            (t0, t1) = (t1, t0);

        if (t0 > tMin)
            tMin = t0;

        if (t1 < tMax)
            tMax = t1;

        return tMin <= tMax;
    }
}
