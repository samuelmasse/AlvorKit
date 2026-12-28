namespace AlvorKit;

[TestClass]
public class EntStorageConcurrencyTest
{
    /// <summary>Verifies concurrent arenas growing sparse pages and disposing Ents never race on shared storage or page-field maps.</summary>
    [TestMethod]
    public void EntArena_ConcurrentPageGrowthAndSparseChurn_PreservesValues()
    {
        const int workers = 16;
        const int rounds = 16;
        const int entsPerRound = 160;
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
                    using var arena = new EntArena();
                    var ents = new EntPtr[entsPerRound];

                    for (var i = 0; i < ents.Length; i++)
                    {
                        var v = (worker << 16) | (round << 8) | i;
                        ents[i] = arena.Alloc()
                            .Mutate()
                            .First(v)
                            .Second(v ^ 0x5A5A)
                            .Third($"w{worker}_{round}_{i}")
                            .Ent;
                    }

                    for (var i = 0; i < ents.Length; i++)
                    {
                        var v = (worker << 16) | (round << 8) | i;
                        Assert.AreEqual(v, ents[i].First);
                        Assert.AreEqual(v ^ 0x5A5A, ents[i].Second);
                        Assert.AreEqual($"w{worker}_{round}_{i}", ents[i].Third);
                    }

                    for (var i = 0; i < ents.Length; i += 2)
                        ents[i].Dispose();

                    for (var i = 1; i < ents.Length; i += 2)
                        Assert.AreEqual($"w{worker}_{round}_{i}", ents[i].Third);
                }
            });
    }

    /// <summary>Verifies concurrent lower-page reuse and rollover across arenas stays lock-free and collision-free.</summary>
    [TestMethod]
    public void EntArena_ConcurrentPageRollover_AllocatesDistinctLiveEnts()
    {
        const int workers = 8;
        const int batchSize = 300;
        using var barrier = new Barrier(workers);

        Parallel.For(
            0,
            workers,
            new ParallelOptions { MaxDegreeOfParallelism = workers },
            worker =>
            {
                using var arena = new EntArena();
                barrier.SignalAndWait();

                for (var round = 0; round < 12; round++)
                {
                    var ents = new EntPtr[batchSize];

                    for (var i = 0; i < batchSize; i++)
                    {
                        var ent = arena.Alloc();
                        ent.Set<int, SparseTagA>(worker * 1000 + i);
                        ent.Set<string, SparseTagB>($"tag_{worker}_{i}");
                        ents[i] = ent;
                    }

                    Assert.AreEqual(batchSize, arena.Allocated);

                    for (var i = 0; i < batchSize; i++)
                    {
                        Assert.AreEqual(worker * 1000 + i, ents[i].Get<int, SparseTagA>());
                        Assert.AreEqual($"tag_{worker}_{i}", ents[i].Get<string, SparseTagB>());
                        ents[i].Dispose();
                    }

                    Assert.AreEqual(0, arena.Allocated);
                }
            });
    }

    private readonly record struct SparseTagA;
    private readonly record struct SparseTagB;
}
