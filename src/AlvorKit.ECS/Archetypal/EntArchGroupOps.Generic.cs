namespace AlvorKit;

/// <summary>Connects one closed archetypal group to allocator cleanup and visitation without adding point-access indirection.</summary>
internal class EntArchGroupOps<A> : EntArchGroupOps
{
    /// <summary>The stateless lifecycle adapter shared by every alloc using this group.</summary>
    internal static readonly EntArchGroupOps<A> Instance = new();

    private EntArchGroupOps() { }

    internal override void Remove(EntMut ent)
    {
        var page = EntStorage<EntArchLoc, A>.Sparse[ent.PageIndex];

        if (page == null)
            return;

        ref var stored = ref page[ent.SubIndex];

        if (stored.Generation != ent.Generation)
            return;

        var loc = stored.Value;
        EntArchRows<A>.Remove(EntReg.PageAllocators[ent.PageIndex], loc.RowSetId, loc.Row);
        stored = default;
    }

    internal override void ClearAlloc(int allocId)
    {
        EntArchRows<A>.ClearAlloc(allocId);
    }

    internal override void Visit(Ent ent, IEntVisitor visitor)
    {
        var page = EntStorage<EntArchLoc, A>.Sparse[ent.PageIndex];

        if (page == null)
            return;

        ref var stored = ref page[ent.SubIndex];

        if (stored.Generation != ent.Generation)
            return;

        var loc = stored.Value;

        foreach (int fieldId in EntArchGraph<A>.FieldIds(loc.ArchId))
            EntArchGraph<A>.ColumnOps(fieldId).Visit(loc.RowSetId, loc.Row, visitor);
    }

    internal override bool TryMutate<TEnt>(TEnt ent, IEntMutator mutator)
    {
        var handle = ent.Handle;
        var page = EntStorage<EntArchLoc, A>.Sparse[handle.PageIndex];

        if (page == null)
            return false;

        ref var stored = ref page[handle.SubIndex];

        if (stored.Generation != handle.Generation)
            return false;

        var loc = stored.Value;

        foreach (int fieldId in EntArchGraph<A>.FieldIds(loc.ArchId))
        {
            if (EntArchGraph<A>.ColumnOps(fieldId).TryMutate(ent, mutator))
                return true;
        }

        return false;
    }
}
