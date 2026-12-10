namespace AlvorKit;

[TestClass]
public class EntIntrospectionTest
{
    /// <summary>Verifies an empty arena enumerates zero Ents and reports liveness through IEntArena.</summary>
    [TestMethod]
    public void EntArena_Ents_EmptyArenaYieldsNothing()
    {
        using var arena = new EntArena();
        IEntArena view = arena;
        var count = 0;

        foreach (var ent in view.Ents)
            count++;

        Assert.IsTrue(view.IsAlive);
        Assert.AreEqual(0, view.Allocated);
        Assert.AreEqual(0, count);
    }

    /// <summary>Verifies EntArena.Ents enumerates across multiple pages, handles individual disposals, Clear, and slot reuse.</summary>
    [TestMethod]
    public void EntArena_Ents_TracksLiveSlotsAcrossPagesDisposalsAndReuse()
    {
        using var arena = new EntArena();
        const int Total = 5000;
        var ptrs = new EntPtr[Total];
        HashSet<Ent> expected = [];

        for (var i = 0; i < Total; i++)
        {
            ptrs[i] = arena.Alloc();
            ptrs[i].First = i;
            expected.Add(ptrs[i]);
        }

        // Dispose scattered slots across word and page boundaries.
        for (var i = 0; i < Total; i += 7)
        {
            expected.Remove(ptrs[i]);
            ptrs[i].Dispose();
            Assert.IsFalse(((Ent)ptrs[i]).IsAlive);
        }

        // Clearing components keeps the Ent alive and enumerable.
        ptrs[1].Clear();
        Assert.IsTrue(((Ent)ptrs[1]).IsAlive);

        // Allocate replacements that reuse freed slots with fresh generations.
        for (var i = 0; i < 200; i++)
        {
            var fresh = arena.Alloc();
            fresh.First = 100_000 + i;
            expected.Add(fresh);
        }

        HashSet<Ent> observed = [];

        foreach (var ent in arena.Ents)
        {
            Assert.IsTrue(ent.IsAlive);
            Assert.IsTrue(observed.Add(ent));
        }

        Assert.AreEqual(expected.Count, arena.Allocated);
        Assert.AreEqual(expected.Count, observed.Count);
        Assert.IsTrue(expected.SetEquals(observed));
    }

    /// <summary>Verifies page reuse after arena disposal begins with a clean liveness bitset.</summary>
    [TestMethod]
    public void EntArena_Ents_RecycledPagesStartCleanAfterArenaDispose()
    {
        var firstArena = new EntArena();

        for (var i = 0; i < 128; i++)
            firstArena.Alloc();

        firstArena.Dispose();

        using var secondArena = new EntArena();
        var live = secondArena.Alloc();
        List<Ent> observed = [];

        foreach (var ent in secondArena.Ents)
            observed.Add(ent);

        Assert.AreEqual(1, observed.Count);
        Assert.AreEqual((Ent)live, observed[0]);
    }

    /// <summary>Verifies accessing or enumerating Ents from default or disposed arenas throws EntArenaDisposedException.</summary>
    [TestMethod]
    public void EntArena_Ents_ThrowsWhenDefaultOrDisposed()
    {
        EntArena defaultArena = default;
        EntEnumerable defaultEnumerable = default;

        Assert.ThrowsExactly<EntArenaDisposedException>(() => defaultArena.Ents.GetEnumerator());
        Assert.ThrowsExactly<EntArenaDisposedException>(() =>
        {
            foreach (var ent in defaultEnumerable)
                Assert.Fail($"Unexpected Ent {ent}.");
        });

        var arena = new EntArena();
        var captured = arena.Ents;
        arena.Dispose();

        Assert.ThrowsExactly<EntArenaDisposedException>(() => arena.Ents.GetEnumerator());
        Assert.ThrowsExactly<EntArenaDisposedException>(() =>
        {
            foreach (var ent in captured)
                Assert.Fail($"Unexpected Ent {ent}.");
        });
    }

    /// <summary>Verifies Ent.Visit traverses sparse and archetypal fields and respects Unset, Clear, and Dispose.</summary>
    [TestMethod]
    public void Ent_Visit_VisitsSparseAndArchetypalComponentsAcrossHandleTypes()
    {
        using var arena = new EntArena();
        var ptr = arena.Alloc();
        ptr.First = 11;
        ptr.Third = "chief";
        ptr.Health = 75;
        ptr.Label = "spartan";

        Ent readHandle = ptr;
        EntMut mutHandle = ptr;
        var visitor = new EntTestRecordingVisitor();

        readHandle.Visit(visitor);
        Assert.AreEqual(4, visitor.Entries.Count);
        Assert.IsTrue(visitor.Entries.Any(e => e.Kind == "sparse" && e.NameType == typeof(EntTestComponents.First) && Equals(e.Value, 11)));
        Assert.IsTrue(visitor.Entries.Any(e =>
            e.Kind == "sparse" &&
            e.NameType == typeof(EntTestComponents.Third) &&
            Equals(e.Value, "chief")));
        Assert.IsTrue(visitor.Entries.Any(e =>
            e.Kind == "archetypal" &&
            e.NameType == typeof(GeneratedArchComponents.Health) &&
            e.GroupType == typeof(GeneratedArchComponents) &&
            Equals(e.Value, 75)));
        Assert.IsTrue(visitor.Entries.Any(e =>
            e.Kind == "archetypal" &&
            e.NameType == typeof(GeneratedArchComponents.Label) &&
            e.GroupType == typeof(GeneratedArchComponents) &&
            Equals(e.Value, "spartan")));

        ptr.UnsetFirst();
        ptr.UnsetLabel();
        visitor.Clear();
        mutHandle.Visit(visitor);
        Assert.AreEqual(2, visitor.Entries.Count);

        ptr.Clear();
        visitor.Clear();
        ptr.Visit(visitor);
        Assert.AreEqual(0, visitor.Entries.Count);

        ptr.First = 9;
        ptr.Dispose();
        visitor.Clear();
        readHandle.Visit(visitor);
        Assert.AreEqual(0, visitor.Entries.Count);

        default(Ent).Visit(visitor);
        Assert.AreEqual(0, visitor.Entries.Count);
    }

    /// <summary>Verifies IEntVisitor clones mixed sparse and archetypal state with zero reflection.</summary>
    [TestMethod]
    public void Ent_Visit_CloneVisitorCopiesSparseAndArchetypalState()
    {
        using var arena = new EntArena();
        var source = arena.Alloc();
        source.First = 42;
        source.Third = "cloned";
        source.Health = 100;
        source.Label = "hero";

        var target = arena.Alloc();
        ((Ent)source).Visit(new EntTestCloneVisitor(target));

        Assert.AreEqual(42, target.First);
        Assert.AreEqual("cloned", target.Third);
        Assert.AreEqual(100, target.Health);
        Assert.AreEqual("hero", target.Label);
    }

    /// <summary>Verifies arena enumeration and component visitation perform zero heap allocations.</summary>
    [TestMethod]
    public void EntArena_EntsAndVisit_AllocateZeroBytes()
    {
        using var arena = new EntArena();

        for (var i = 0; i < 64; i++)
        {
            var ptr = arena.Alloc();
            ptr.First = i;
            ptr.Health = i * 2;
        }

        var visitor = new EntTestCountingVisitor();

        // Warm up static storage and JIT paths before measuring allocations.
        foreach (var ent in arena.Ents)
            ent.Visit(visitor);

        visitor.Reset();
        var before = GC.GetAllocatedBytesForCurrentThread();

        foreach (var ent in arena.Ents)
            ent.Visit(visitor);

        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.AreEqual(0L, allocated);
        Assert.AreEqual(64, visitor.SparseCount);
        Assert.AreEqual(64, visitor.ArchetypalCount);
        Assert.AreEqual(64 * 63 / 2 * 3, visitor.IntSum);
    }
}
