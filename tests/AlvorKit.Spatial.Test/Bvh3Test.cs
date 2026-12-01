namespace AlvorKit;

[TestClass]
public class Bvh3Test
{
    /// <summary>Bvh3 indexes items across multiple split levels and returns exact overlapping subsets.</summary>
    [TestMethod]
    public void Bvh3_Query_FindsIntersectingItemsOnly()
    {
        var items = new Bvh3Item<int>[32];

        for (var i = 0; i < items.Length; i++)
        {
            var origin = new Vec3(i * 3f, 0f, 0f);
            items[i] = new(new(origin, origin + Vec3.One), i);
        }

        var bvh = new Bvh3<int>(items);
        Span<int> hits = stackalloc int[8];
        var count = bvh.Query(new((5.5f, -1f, -1f), (12.5f, 2f, 2f)), hits);

        Assert.AreEqual(32, bvh.Count);
        Assert.AreEqual(3, count);
        var slice = hits[..count];
        Assert.IsTrue(slice.Contains(2));
        Assert.IsTrue(slice.Contains(3));
        Assert.IsTrue(slice.Contains(4));
    }

    /// <summary>Bvh3 filtered query skips rejected payloads while visiting matching items.</summary>
    [TestMethod]
    public void Bvh3_QueryWithPredicate_SkipsFilteredPayloads()
    {
        Bvh3Item<int>[] items =
        [
            new(new(Vec3.Zero, Vec3.One), 1),
            new(new(Vec3.Zero, Vec3.One), 2),
            new(new(Vec3.Zero, Vec3.One), 3),
        ];
        var bvh = new Bvh3<int>(items);
        var sum = 0;

        bvh.Query(new((-1, -1, -1), (2, 2, 2)), value => value != 2, value => sum += value);

        Assert.AreEqual(4, sum);
    }

    /// <summary>SweptCollision3 detects floor contact for both vertical capsules and spheres.</summary>
    [TestMethod]
    public void SweptCollision3_CastCapsuleAndSphere_DetectFloorImpact()
    {
        var floor = new Triangle3((-5, -5, 0), (5, -5, 0), (0, 5, 0));
        var spine = new Segment3((0, 0, 2.5f), (0, 0, 3.5f));

        Assert.IsTrue(SweptCollision3.CastCapsule(floor, spine, 0.5f, (0, 0, -4f), 1f, out var capsuleHit));
        Assert.AreEqual(0.5f, capsuleHit.Fraction, 0.002f);
        Assert.AreEqual(1f, capsuleHit.Normal.Z, 0.002f);

        Assert.IsTrue(SweptCollision3.CastSphere(floor, (0, 0, 2.5f), 0.5f, (0, 0, -4f), 1f, out var sphereHit));
        Assert.AreEqual(0.5f, sphereHit.Fraction, 0.002f);
        Assert.AreEqual(1f, sphereHit.Normal.Z, 0.002f);

        Assert.IsFalse(SweptCollision3.CastSphere(floor, (0, 0, 2.5f), 0.5f, (0, 0, 4f), 1f, out _));
    }
}
