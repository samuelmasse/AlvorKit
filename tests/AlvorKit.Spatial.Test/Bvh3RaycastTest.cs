namespace AlvorKit;

/// <summary>Tests <see cref="Bvh3{T}"/> raycast slab accuracy, nearest-first pruning, and edge cases.</summary>
[TestClass]
public class Bvh3RaycastTest
{
    /// <summary>Nearest raycast hits the closest box along the ray and respects maxDistance.</summary>
    [TestMethod]
    public void Raycast_NearestAndMaxDistance_ReturnsClosestHit()
    {
        var items = new Bvh3Item<int>[64];

        for (var i = 0; i < items.Length; i++)
        {
            var x = (i + 1) * 4f;
            items[i] = new(new((x, -1f, -1f), (x + 2f, 1f, 1f)), i);
        }

        var bvh = new Bvh3<int>(items);
        var ray = new Ray3(Vec3.Zero, Vec3.UnitX);

        Assert.IsTrue(bvh.Raycast(ray, 500f, out var hit));
        Assert.AreEqual(0, hit.Item.Value);
        Assert.AreEqual(4f, hit.Distance, 0.001f);

        Assert.IsFalse(bvh.Raycast(ray, 3.5f, out _));

        var reverseRay = new Ray3((300f, 0f, 0f), -Vec3.UnitX);
        Assert.IsTrue(bvh.Raycast(reverseRay, 500f, out var reverseHit));
        Assert.AreEqual(63, reverseHit.Item.Value);
        Assert.AreEqual(42f, reverseHit.Distance, 0.001f);
    }

    /// <summary>Custom ref-struct visitor tightening maxDistance prunes farther subtrees via nearest-first child order.</summary>
    [TestMethod]
    public void Raycast_CustomRefVisitor_TightensMaxDistanceAndPrunesFarBranches()
    {
        var items = new Bvh3Item<int>[128];

        for (var i = 0; i < items.Length; i++)
        {
            var x = i * 3f;
            items[i] = new(new((x, -0.5f, -0.5f), (x + 1f, 0.5f, 0.5f)), i);
        }

        var bvh = new Bvh3<int>(items);
        var visitor = new TighteningVisitor();
        bvh.Raycast(new((-2f, 0f, 0f), Vec3.UnitX), 1000f, ref visitor);

        Assert.AreEqual(0, visitor.BestValue);
        Assert.AreEqual(2f, visitor.BestDistance, 0.001f);
        Assert.IsTrue(visitor.VisitCount < 16, $"Expected nearest-first pruning (< 16 visits), got {visitor.VisitCount}.");
    }

    /// <summary>Axis-parallel rays on boundaries, rays starting inside boxes, filtered queries, and sorted spans behave cleanly.</summary>
    [TestMethod]
    public void Raycast_EdgeCasesAndSpanAll_BehaveDeterministically()
    {
        Bvh3Item<int>[] items =
        [
            new(new((0f, 0f, 0f), (2f, 2f, 2f)), 10),
            new(new((5f, 0f, 0f), (7f, 2f, 2f)), 20),
            new(new((10f, 0f, 0f), (12f, 2f, 2f)), 30),
        ];
        var bvh = new Bvh3<int>(items);

        // Starting inside box 10 returns distance 0.
        Assert.IsTrue(bvh.Raycast(new((1f, 1f, 1f), Vec3.UnitX), 100f, out var inside));
        Assert.AreEqual(10, inside.Item.Value);
        Assert.AreEqual(0f, inside.Distance, 0.0001f);

        // Axis-parallel ray on exact Y=0, Z=0 boundary with dir=(1,0,0) avoids 0*Inf NaN.
        Assert.IsTrue(bvh.Raycast(new((-1f, 0f, 0f), Vec3.UnitX), 100f, out var boundary));
        Assert.AreEqual(10, boundary.Item.Value);
        Assert.AreEqual(1f, boundary.Distance, 0.0001f);

        // Filtered raycast skips box 10 and hits box 20.
        Assert.IsTrue(bvh.Raycast(new((-1f, 1f, 1f), Vec3.UnitX), 100f, value => value != 10, out var filtered));
        Assert.AreEqual(20, filtered.Item.Value);
        Assert.AreEqual(6f, filtered.Distance, 0.001f);

        // Span collection returns hits sorted ascending by distance.
        Span<Bvh3RayHit<int>> all = stackalloc Bvh3RayHit<int>[8];
        var count = bvh.Raycast(new((15f, 1f, 1f), -Vec3.UnitX), 100f, all);
        Assert.AreEqual(3, count);
        Assert.AreEqual(30, all[0].Item.Value);
        Assert.AreEqual(20, all[1].Item.Value);
        Assert.AreEqual(10, all[2].Item.Value);

        // Negative maxDistance and empty BVH return no hits.
        Assert.IsFalse(bvh.Raycast(new(Vec3.Zero, Vec3.UnitX), -1f, out _));
        var empty = new Bvh3<int>([]);
        Assert.IsFalse(empty.Raycast(new(Vec3.Zero, Vec3.UnitX), 100f, out _));
    }

    private ref struct TighteningVisitor : IBvh3RayVisitor<int>
    {
        private int visitCount;
        private int bestValue;
        private float bestDistance;
        private bool found;

        internal readonly int VisitCount => visitCount;
        internal readonly int BestValue => bestValue;
        internal readonly float BestDistance => bestDistance;

        public void Visit(in Bvh3Item<int> item, float entryDistance, ref float maxDistance)
        {
            visitCount++;

            if (found && entryDistance >= bestDistance)
                return;

            found = true;
            bestValue = item.Value;
            bestDistance = entryDistance;
            maxDistance = entryDistance;
        }
    }
}
