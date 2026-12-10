namespace AlvorKit;

[TestClass]
public class EntIdxIntrospectionTest
{
    /// <summary>Verifies EntIdxArena implements IEntArena and enumerates live Ents without exposing dead slots.</summary>
    [TestMethod]
    public void EntIdxArena_IEntArena_EnumeratesLiveEntsAndRejectsDisposed()
    {
        using var context = new EntIdxContext();
        using var arena = new EntIdxArena(context);
        IEntArena view = arena;

        var a = arena.Alloc();
        var b = arena.Alloc();
        var c = arena.Alloc();
        b.Dispose();

        List<Ent> observed = [];

        foreach (var ent in view.Ents)
            observed.Add(ent);

        Assert.IsTrue(view.IsAlive);
        Assert.AreEqual(2, view.Allocated);
        Assert.AreEqual(2, observed.Count);
        CollectionAssert.Contains(observed, (Ent)a);
        CollectionAssert.Contains(observed, (Ent)c);
        CollectionAssert.DoesNotContain(observed, (Ent)b);

        arena.Dispose();
        Assert.IsFalse(view.IsAlive);
        Assert.ThrowsExactly<EntArenaDisposedException>(() => view.Ents.GetEnumerator());
    }

    /// <summary>Verifies EntIdxBag and EntIdxGatedBag expose dense membership through IEntIdxBag without reflection.</summary>
    [TestMethod]
    public void EntIdxBag_IEntIdxBag_ExposesCountEntsAndContainsPolymorphically()
    {
        using var context = new EntIdxContext();
        var bag = new EntIdxBag<EntIdxTestComponents.IsThing>();
        var gated = new EntIdxGatedBag<EntIdxTestComponents.IsThing, EntIdxTestComponents.IsGateA>();
        context.AddBag(bag);
        context.AddGatedBag(gated);

        using var arena = new EntIdxArena(context);
        var first = arena.Alloc();
        first.IsThing = true;

        var second = arena.Alloc();
        second.IsThing = true;
        second.IsGateA = true;

        IEntIdxBag bagView = bag;
        IEntIdxBag gatedView = gated;

        Assert.AreEqual(2, bagView.Count);
        Assert.AreEqual(2, bagView.Ents.Length);
        Assert.IsTrue(bagView.Contains(first));
        Assert.IsTrue(bagView.Contains(second));

        Assert.AreEqual(1, gatedView.Count);
        Assert.AreEqual(1, gatedView.Ents.Length);
        Assert.IsFalse(gatedView.Contains(first));
        Assert.IsTrue(gatedView.Contains(second));
    }

    /// <summary>Verifies Indexed Ent visitation includes user sparse and archetypal components and hides internal bag indexes.</summary>
    [TestMethod]
    public void EntIdx_Visit_ExcludesInternalBagIndexComponents()
    {
        using var context = new EntIdxContext();
        var bag = new EntIdxBag<EntIdxTestComponents.IsThing>();
        var gated = new EntIdxGatedBag<EntIdxTestComponents.IsThing, EntIdxTestComponents.IsGateA>();
        context.AddBag(bag);
        context.AddGatedBag(gated);

        using var arena = new EntIdxArena(context);
        var ptr = arena.Alloc();
        ptr.IsThing = true;
        ptr.IsGateA = true;
        ptr.Value = 99;
        ptr.ArchValue = 12;

        EntMutIdx mut = ptr;
        var visitor = new EntIdxRecordingVisitor();
        ptr.Visit(visitor);

        Assert.AreEqual(4, visitor.Entries.Count);
        Assert.IsTrue(visitor.Entries.Any(e => e.Kind == "sparse" && e.NameType == typeof(EntIdxTestComponents.IsThing)));
        Assert.IsTrue(visitor.Entries.Any(e => e.Kind == "sparse" && e.NameType == typeof(EntIdxTestComponents.IsGateA)));
        Assert.IsTrue(visitor.Entries.Any(e =>
            e.Kind == "sparse" &&
            e.NameType == typeof(EntIdxTestComponents.Value) &&
            Equals(e.Value, 99)));
        Assert.IsTrue(visitor.Entries.Any(e =>
            e.Kind == "archetypal" &&
            e.NameType == typeof(EntIdxTestComponents.ArchValue) &&
            e.GroupType == typeof(EntIdxTestComponents) &&
            Equals(e.Value, 12)));

        visitor.Clear();
        mut.Visit(visitor);
        Assert.AreEqual(4, visitor.Entries.Count);
    }
}
