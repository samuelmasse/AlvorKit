namespace AlvorKit;

[TestClass]
public class EntIdxConcurrencyTest
{
    /// <summary>Verifies independent indexed contexts and bags can run concurrently across many workers without registry races.</summary>
    [TestMethod]
    public void EntIdxContext_ConcurrentWorkersWithBagsAndHooks_AreIsolated()
    {
        const int workers = 16;
        const int rounds = 10;
        const int count = 64;
        using var barrier = new Barrier(workers);

        Parallel.For(
            0,
            workers,
            new ParallelOptions { MaxDegreeOfParallelism = workers },
            worker =>
            {
                barrier.SignalAndWait();

                for (var round = 0; round < rounds; round++)
                {
                    using var context = new EntIdxContext();
                    var writeCount = 0;
                    context.OnWrite<int, EntIdxTestComponents.Value>(_ => writeCount++);
                    var bag = new EntIdxBag<EntIdxTestComponents.IsReady>();
                    context.AddBag(bag);

                    using var arena = new EntIdxArena(context);
                    var ents = new EntPtrIdx[count];

                    for (var i = 0; i < count; i++)
                    {
                        var ent = arena.Alloc();
                        ent.Value = (worker << 12) | i;
                        ent.Name = $"idx_{worker}_{round}_{i}";
                        ent.IsReady = (i & 1) == 0;
                        ents[i] = ent;
                    }

                    Assert.AreEqual(count, writeCount);
                    Assert.AreEqual(count / 2, bag.Count);

                    for (var i = 0; i < count; i++)
                    {
                        Assert.AreEqual((worker << 12) | i, ents[i].Value);
                        Assert.AreEqual($"idx_{worker}_{round}_{i}", ents[i].Name);
                        ents[i].Dispose();
                    }

                    Assert.AreEqual(0, bag.Count);
                }
            });
    }
}
