namespace AlvorKit;

[TestClass]
public class Transform3Test
{
    /// <summary>Transform3 composes translation, rotation, and non-uniform scale consistently with its matrix and inverse.</summary>
    [TestMethod]
    public void Transform3_MatrixAndInverse_RoundTripPoints()
    {
        var rotation = Quat.CreateFromAxisAngle(Vec3.UnitZ, float.Pi / 2f);
        var transform = new Transform3((2, -3, 4), rotation, (2, 3, 4));
        var point = new Vec3(1, 2, -1);

        var world = transform.TransformPoint(point);
        var matrixWorld = (transform.Matrix * new Vec4(point, 1f)).Xyz;
        var roundTrip = transform.InverseTransformPoint(world);
        var uniform = new Transform3((2, -3, 4), rotation, 2.5f);
        var uniformRoundTrip = uniform.Inverse.TransformPoint(uniform.TransformPoint(point));

        Assert.AreEqual(matrixWorld.X, world.X, 0.0001f);
        Assert.AreEqual(matrixWorld.Y, world.Y, 0.0001f);
        Assert.AreEqual(matrixWorld.Z, world.Z, 0.0001f);
        Assert.AreEqual(point.X, roundTrip.X, 0.0001f);
        Assert.AreEqual(point.Y, roundTrip.Y, 0.0001f);
        Assert.AreEqual(point.Z, roundTrip.Z, 0.0001f);
        Assert.AreEqual(point.X, uniformRoundTrip.X, 0.0001f);
        Assert.AreEqual(point.Y, uniformRoundTrip.Y, 0.0001f);
        Assert.AreEqual(point.Z, uniformRoundTrip.Z, 0.0001f);
    }

    /// <summary>Transform3 blends position, scale, and shortest-arc rotation.</summary>
    [TestMethod]
    public void Transform3_Blend_InterpolatesHalfway()
    {
        var from = new Transform3(Vec3.Zero, Quat.Identity, 1f);
        var to = new Transform3((4, 0, 2), Quat.CreateFromAxisAngle(Vec3.UnitY, float.Pi / 2f), 3f);

        var mid = Transform3.Blend(from, to, 0.5f);
        var rotated = mid.Rotation * Vec3.UnitX;

        Assert.AreEqual(2f, mid.Position.X, 0.0001f);
        Assert.AreEqual(1f, mid.Position.Z, 0.0001f);
        Assert.AreEqual(2f, mid.Scale.X, 0.0001f);
        Assert.AreEqual(MathF.Cos(float.Pi / 4f), rotated.X, 0.001f);
    }

    /// <summary>ScalarMath.WrapAngle maps arbitrary angles into [-pi, pi).</summary>
    [TestMethod]
    public void ScalarMath_WrapAngle_NormalizesIntoSignedTurn()
    {
        Assert.AreEqual(-float.Pi, ScalarMath.WrapAngle(float.Pi), 0.0001f);
        Assert.AreEqual(0.5f, ScalarMath.WrapAngle((3f * float.Tau) + 0.5f), 0.0001f);
        Assert.AreEqual(-0.5f, ScalarMath.WrapAngle((-2f * float.Tau) - 0.5f), 0.0001f);
    }

    /// <summary>Segment3 closest points returns exact skew-segment contact points and distance.</summary>
    [TestMethod]
    public void Segment3_ClosestPoints_FindsSkewSeparation()
    {
        var a = new Segment3((0, 0, 0), (2, 0, 0));
        var b = new Segment3((1, -1, 3), (1, 1, 3));

        var (first, second) = a.ClosestPoints(b);

        Assert.AreEqual(new Vec3(1, 0, 0), first);
        Assert.AreEqual(new Vec3(1, 0, 3), second);
        Assert.AreEqual(3f, a.DistanceTo(b), 0.0001f);
    }

    /// <summary>Vec3.OrthonormalBasis yields unit-length mutually perpendicular vectors across both poles.</summary>
    [TestMethod]
    public void Vec3_OrthonormalBasis_ProducesRightHandedFrame()
    {
        Vec3[] normals = [Vec3.UnitZ, -Vec3.UnitZ, new Vec3(1, 2, -3).Normalized];

        foreach (var normal in normals)
        {
            var (tangent, bitangent) = normal.OrthonormalBasis();
            Assert.AreEqual(1f, tangent.Length, 0.0001f);
            Assert.AreEqual(1f, bitangent.Length, 0.0001f);
            Assert.AreEqual(0f, Vec3.Dot(normal, tangent), 0.0001f);
            Assert.AreEqual(0f, Vec3.Dot(normal, bitangent), 0.0001f);
            Assert.AreEqual(0f, Vec3.Dot(tangent, bitangent), 0.0001f);
        }
    }
}
