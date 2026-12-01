namespace AlvorKit;

/// <summary>Closest-point and distance extensions for <see cref="Segment3"/>.</summary>
public static class Segment3Extensions
{
    private const float Epsilon = 1e-12f;

    /// <summary>Computes the pair of closest points between two finite 3D line segments.</summary>
    public static (Vec3 First, Vec3 Second) ClosestPoints(this Segment3 first, Segment3 second)
    {
        var d1 = first.Direction;
        var d2 = second.Direction;
        var r = first.Start - second.Start;
        var a = d1.LengthSquared;
        var e = d2.LengthSquared;
        var f = Vec3.Dot(d2, r);
        float s;
        float t;

        if (a <= Epsilon && e <= Epsilon)
            return (first.Start, second.Start);

        if (a <= Epsilon)
        {
            s = 0f;
            t = Math.Clamp(f / e, 0f, 1f);
        }
        else
        {
            var c = Vec3.Dot(d1, r);

            if (e <= Epsilon)
            {
                t = 0f;
                s = Math.Clamp(-c / a, 0f, 1f);
            }
            else
            {
                var b = Vec3.Dot(d1, d2);
                var denom = (a * e) - (b * b);
                s = denom > Epsilon ? Math.Clamp(((b * f) - (c * e)) / denom, 0f, 1f) : 0f;
                t = ((b * s) + f) / e;

                if (t < 0f)
                {
                    t = 0f;
                    s = Math.Clamp(-c / a, 0f, 1f);
                }
                else if (t > 1f)
                {
                    t = 1f;
                    s = Math.Clamp((b - c) / a, 0f, 1f);
                }
            }
        }

        return (first.PointAt(s), second.PointAt(t));
    }

    /// <summary>Returns the squared shortest distance between two finite 3D line segments.</summary>
    public static float DistanceSquaredTo(this Segment3 first, Segment3 second)
    {
        var (a, b) = first.ClosestPoints(second);
        return (a - b).LengthSquared;
    }

    /// <summary>Returns the shortest distance between two finite 3D line segments.</summary>
    public static float DistanceTo(this Segment3 first, Segment3 second) => MathF.Sqrt(first.DistanceSquaredTo(second));
}
