namespace AlvorKit;

/// <summary>Basis construction extensions for <see cref="Vec3"/>.</summary>
public static class Vec3Extensions
{
    /// <summary>Builds a right-handed orthonormal tangent/bitangent pair perpendicular to a unit normal.</summary>
    public static (Vec3 Tangent, Vec3 Bitangent) OrthonormalBasis(this Vec3 normal)
    {
        var unit = normal.NormalizedOr(Vec3.UnitZ);
        var sign = MathF.CopySign(1f, unit.Z);
        var a = -1f / (sign + unit.Z);
        var b = unit.X * unit.Y * a;
        var tangent = new Vec3(1f + (sign * unit.X * unit.X * a), sign * b, -sign * unit.X);
        var bitangent = new Vec3(b, sign + (unit.Y * unit.Y * a), -unit.Y);
        return (tangent, bitangent);
    }
}
