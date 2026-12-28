namespace AlvorKit;

/// <summary>Multi-plane velocity clipping helpers for <see cref="KinematicSlide3"/>.</summary>
internal static class KinematicPlaneClip3
{
    private const float Epsilon = 1e-6f;

    /// <summary>Appends <paramref name="normal"/> to <paramref name="planes"/> unless a nearly parallel plane is already present.</summary>
    internal static void AddPlane(Span<Vec3> planes, ref int count, Vec3 normal)
    {
        for (var i = 0; i < count; i++)
        {
            if (Vec3.Dot(planes[i], normal) > 0.999f)
                return;
        }

        if (count < planes.Length)
            planes[count++] = normal;
    }

    /// <summary>Clips <paramref name="vector"/> against up to three intersecting contact planes (plane, crease, or corner).</summary>
    internal static Vec3 ClipAgainstPlanes(Vec3 vector, ReadOnlySpan<Vec3> planes)
    {
        var result = ClipPlane(vector, planes[^1]);

        for (var i = 0; i < planes.Length; i++)
        {
            if (Vec3.Dot(result, planes[i]) >= -Epsilon)
                continue;

            result = ClipPlane(result, planes[i]);

            for (var j = 0; j < planes.Length; j++)
            {
                if (j == i || Vec3.Dot(result, planes[j]) >= -Epsilon)
                    continue;

                var crease = Vec3.Cross(planes[i], planes[j]);
                var creaseSq = crease.LengthSquared;
                result = creaseSq > Epsilon * Epsilon ? crease * (Vec3.Dot(vector, crease) / creaseSq) : Vec3.Zero;

                for (var k = 0; k < planes.Length; k++)
                {
                    if (k != i && k != j && Vec3.Dot(result, planes[k]) < -Epsilon)
                        return Vec3.Zero;
                }
            }
        }

        return result;
    }

    private static Vec3 ClipPlane(Vec3 vector, Vec3 normal)
    {
        var into = Vec3.Dot(vector, normal);
        return into < 0f ? vector - (normal * into) : vector;
    }
}
