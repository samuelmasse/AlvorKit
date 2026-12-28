namespace AlvorKit;

/// <summary>Tests capsule/sphere depenetration, segment-interior piercing, multi-plane slide, slope clamping, and step-up.</summary>
[TestClass]
public class KinematicSlide3Test
{
    /// <summary>Depenetration resolves a capsule spine piercing the interior of a large triangle cleanly.</summary>
    [TestMethod]
    public void DepenetrateCapsule_SpinePiercesTriangleInterior_PushesOutAlongNormal()
    {
        var floor = new Triangle3((-20f, -20f, 0f), (20f, -20f, 0f), (0f, 20f, 0f));
        var spine = new Segment3((0f, 0f, -0.2f), (0f, 0f, 0.8f));

        Assert.IsTrue(SweptCollision3.TryDepenetrateCapsule(floor, spine, 0.5f, out var push));
        Assert.AreEqual(0f, push.X, 0.001f);
        Assert.AreEqual(0f, push.Y, 0.001f);
        Assert.AreEqual(0.7f, push.Z, 0.001f);

        var resolved = new Segment3(spine.Start + push, spine.End + push);
        Assert.IsFalse(SweptCollision3.TryDepenetrateCapsule(floor, resolved, 0.5f, out _));
    }

    /// <summary>Deepest-first sphere depenetration resolves a 90-degree corner and avoids double-pushing coplanar seams.</summary>
    [TestMethod]
    public void DepenetrateSphere_CoplanarSeamAndCorner_ResolvesWithoutOvershoot()
    {
        Triangle3[] coplanarFloor =
        [
            new((-5f, -5f, 0f), (5f, -5f, 0f), (5f, 5f, 0f)),
            new((-5f, -5f, 0f), (5f, 5f, 0f), (-5f, 5f, 0f)),
        ];

        Assert.IsTrue(SweptCollision3.DepenetrateSphere(coplanarFloor, (0f, 0f, 0.3f), 0.5f, 4, out var floorPush));
        Assert.AreEqual(0.2f, floorPush.Z, 0.001f);

        Triangle3[] corner =
        [
            new((1f, -5f, -5f), (1f, 5f, -5f), (1f, 5f, 5f)),
            new((-5f, 1f, -5f), (5f, 1f, 5f), (5f, 1f, -5f)),
        ];

        Assert.IsTrue(SweptCollision3.DepenetrateSphere(corner, (0.7f, 0.7f, 0f), 0.5f, 4, out var cornerPush));
        Assert.AreEqual(-0.2f, cornerPush.X, 0.002f);
        Assert.AreEqual(-0.2f, cornerPush.Y, 0.002f);
    }

    /// <summary>Multi-plane move-and-slide glides along a single wall and stops cleanly in an acute 60-degree wedge.</summary>
    [TestMethod]
    public void MoveAndSlide_WallAndAcuteWedge_SlidesAndStopsCleanly()
    {
        var wall = Quad((2f, -10f, 0f), (2f, 10f, 0f), (2f, 10f, 5f), (2f, -10f, 5f));
        var spine = new Segment3((0f, 0f, 0.5f), (0f, 0f, 1.5f));
        var config = KinematicSlideConfig.Default(Vec3.UnitZ);

        var wallResult = KinematicSlide3.MoveAndSlide(wall, spine, 0.5f, (3f, 2f, 0f), config);
        Assert.IsTrue(wallResult.HitWall);
        Assert.AreEqual(1.5f, wallResult.Displacement.X, 0.01f);
        Assert.AreEqual(2f, wallResult.Displacement.Y, 0.01f);

        // Two walls forming a 60-degree wedge pointing toward +X/+Y.
        Triangle3[] wedge =
        [
            new((2f, -5f, 0f), (2f, 5f, 0f), (2f, 5f, 5f)),
            new((2f, -5f, 0f), (2f, 5f, 5f), (2f, -5f, 5f)),
            new((-2f, 2f, 0f), (4f, -1.464f, 0f), (4f, -1.464f, 5f)),
            new((-2f, 2f, 0f), (4f, -1.464f, 5f), (-2f, 2f, 5f)),
        ];

        var wedgeResult = KinematicSlide3.MoveAndSlide(wedge, spine, 0.5f, (5f, 5f, 0f), config);
        Assert.IsTrue(wedgeResult.HitWall);
        Assert.IsTrue(wedgeResult.Displacement.X <= 1.51f, $"Expected wedge X <= 1.51, got {wedgeResult.Displacement.X}");
        var endSpine = new Segment3(spine.Start + wedgeResult.Displacement, spine.End + wedgeResult.Displacement);
        Assert.IsFalse(SweptCollision3.DepenetrateCapsule(wedge, endSpine, 0.49f, 2, out _));
    }

    /// <summary>Walkable 30-degree ramps allow climbing, while steep 70-degree slopes clamp horizontal push without climbing.</summary>
    [TestMethod]
    public void MoveAndSlide_SlopeClamping_ClimbsWalkableRampAndBlocksSteepSlope()
    {
        var config = KinematicSlideConfig.Create(Vec3.UnitZ, 45f * MathF.PI / 180f, 0f);
        var spine = new Segment3((0f, 0f, 0.5f), (0f, 0f, 1.5f));

        // 30-degree ramp rising along +X.
        var ramp30 = Quad((1f, -5f, 0f), (5f, -5f, 4f * MathF.Tan(30f * MathF.PI / 180f)),
            (5f, 5f, 4f * MathF.Tan(30f * MathF.PI / 180f)), (1f, 5f, 0f));
        var walkable = KinematicSlide3.MoveAndSlide(ramp30, spine, 0.5f, (2f, 0f, 0f), config);
        Assert.IsTrue(walkable.Grounded);
        Assert.IsFalse(walkable.HitWall);
        Assert.IsTrue(walkable.Displacement.Z > 0.2f, $"Expected upward climb on 30-deg ramp, got Z={walkable.Displacement.Z}");

        // 70-degree cliff rising along +X.
        var ramp70 = Quad((1.5f, -5f, 0f), (3.5f, -5f, 2f * MathF.Tan(70f * MathF.PI / 180f)),
            (3.5f, 5f, 2f * MathF.Tan(70f * MathF.PI / 180f)), (1.5f, 5f, 0f));
        var steep = KinematicSlide3.MoveAndSlide(ramp70, spine, 0.5f, (2f, 1f, 0f), config);
        Assert.IsTrue(steep.HitWall);
        Assert.IsTrue(steep.Displacement.Z <= 0.02f, $"Expected steep slope to block upward climb, got Z={steep.Displacement.Z}");
        Assert.IsTrue(steep.Displacement.Y > 0.8f, $"Expected sideways slide along steep slope, got Y={steep.Displacement.Y}");
    }

    /// <summary>Step-up climbs stairs within StepHeight, rejects stairs taller than StepHeight, and works over a Bvh3.</summary>
    [TestMethod]
    public void MoveAndSlide_StepUp_ClimbsReachableStairAndRejectsTallStep()
    {
        var spine = new Segment3((0f, 0f, 0.5f), (0f, 0f, 1.5f));
        var config = KinematicSlideConfig.Create(Vec3.UnitZ, 45f * MathF.PI / 180f, 0.4f);

        // Floor + 0.3-unit stair step at x=1.0.
        var lowStair = BuildStairMesh(0.3f);
        var bvh = BuildTriangleBvh(lowStair);
        var climbed = KinematicSlide3.MoveAndSlide(bvh, spine, 0.5f, (1.5f, 0f, 0f), config);

        Assert.IsTrue(climbed.SteppedUp);
        Assert.IsTrue(climbed.Grounded);
        Assert.AreEqual(1.5f, climbed.Displacement.X, 0.02f);
        Assert.AreEqual(0.3f, climbed.Displacement.Z, 0.02f);

        // 0.6-unit stair exceeds StepHeight (0.4) -> blocked.
        var tallStair = BuildStairMesh(0.6f);
        var blocked = KinematicSlide3.MoveAndSlide(tallStair, spine, 0.5f, (1.5f, 0f, 0f), config);
        Assert.IsFalse(blocked.SteppedUp);
        Assert.IsTrue(blocked.HitWall);
        Assert.IsTrue(blocked.Displacement.X < 0.6f, $"Expected tall step to block X < 0.6, got {blocked.Displacement.X}");
        Assert.AreEqual(0f, blocked.Displacement.Z, 0.02f);
    }

    private static Triangle3[] BuildStairMesh(float stepHeight)
    {
        var floor = Quad((-5f, -5f, 0f), (5f, -5f, 0f), (5f, 5f, 0f), (-5f, 5f, 0f));
        var riser = Quad((1f, -5f, 0f), (1f, 5f, 0f), (1f, 5f, stepHeight), (1f, -5f, stepHeight));
        var tread = Quad((1f, -5f, stepHeight), (5f, -5f, stepHeight), (5f, 5f, stepHeight), (1f, 5f, stepHeight));
        return [.. floor, .. riser, .. tread];
    }

    private static Bvh3<Triangle3> BuildTriangleBvh(ReadOnlySpan<Triangle3> triangles)
    {
        var items = new Bvh3Item<Triangle3>[triangles.Length];

        for (var i = 0; i < triangles.Length; i++)
        {
            var tri = triangles[i];
            var bounds = Box3.CreateFromCorners(tri.A, tri.B).Including(tri.C);
            items[i] = new(bounds, tri);
        }

        return new(items);
    }

    private static Triangle3[] Quad(Vec3 a, Vec3 b, Vec3 c, Vec3 d) => [new(a, b, c), new(a, c, d)];
}
