namespace AlvorKit;

/// <summary>Provides allocator lifecycle operations for one registered archetypal group.</summary>
internal abstract class EntArchGroupOps
{
    /// <summary>Removes an Ent from this group when it currently owns a row.</summary>
    internal abstract void Remove(EntMut ent);

    /// <summary>Returns every alloc-local row and component array owned by this group.</summary>
    internal abstract void ClearAlloc(int allocId);

    /// <summary>Visits every archetypal column present on <paramref name="ent"/> within this group without boxing.</summary>
    internal abstract void Visit(Ent ent, IEntVisitor visitor);

    /// <summary>Invokes <paramref name="mutator"/> for each archetypal column on <paramref name="ent"/> until one handles it.</summary>
    internal abstract bool TryMutate<TEnt>(TEnt ent, IEntMutator mutator) where TEnt : IEntMut;
}
