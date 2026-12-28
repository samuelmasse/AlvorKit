namespace AlvorKit;

internal class EntAllocator(int allocatorIndex)
{
    private readonly List<int> pages = [];
    private readonly ConcurrentBag<int> free = [];
    // The alloc owner is the sole reader and writer of archetypal rows.
    private readonly List<EntArchGroupOps> archGroups = [];

    /// <summary>Packed (limitIndex &lt;&lt; 32 | nextIndex) cursor published atomically across page rollovers.</summary>
    private long pageCursor;
    private int generation;

    internal Span<int> Pages => CollectionsMarshal.AsSpan(pages);
    internal int Capacity => Pages.Length * EntReg.PageSize;
    internal int Free => BagFree + PageFree;
    internal int BagFree => free.Count;

    internal int PageFree
    {
        get
        {
            long cursor = Volatile.Read(ref pageCursor);
            return (int)(cursor >> 32) - (int)cursor;
        }
    }

    internal ref int Generation => ref generation;

    internal int Next()
    {
        int index = TryAllocFromCurrentPage();
        if (index >= 0)
            return index;

        if (free.TryTake(out index))
            return index;

        lock (this)
        {
            index = TryAllocFromCurrentPage();
            if (index >= 0)
                return index;

            return AllocFromNewPage();
        }
    }

    private int AllocFromNewPage()
    {
        if (EntReg.FreePages.TryTake(out int nextPage))
        {
            lock (EntReg.Lock)
                Volatile.Write(ref EntReg.PageAllocators[nextPage], allocatorIndex);
        }
        else nextPage = CreateNewPage();

        pages.Add(nextPage);

        int start = nextPage * EntReg.PageSize;
        int end = start + EntReg.PageSize;
        Volatile.Write(ref pageCursor, PackCursor(start + 1, end));
        return start;
    }

    private int CreateNewPage()
    {
        lock (EntReg.Lock)
        {
            int nextPage = EntReg.NextPage++;

            if (nextPage >= EntReg.PageAllocators.Length)
            {
                var grown = new int[EntReg.PageAllocators.Length * 2];
                EntReg.PageAllocators.AsSpan().CopyTo(grown);
                grown.AsSpan(EntReg.PageAllocators.Length).Fill(-1);
                grown[nextPage] = allocatorIndex;
                Volatile.Write(ref EntReg.PageAllocators, grown);
            }
            else Volatile.Write(ref EntReg.PageAllocators[nextPage], allocatorIndex);

            if (nextPage >= EntReg.PageGenerations.Length)
                EntReg.Grow(ref EntReg.PageGenerations, EntReg.PageGenerations.Length * 2);

            Volatile.Write(ref EntReg.PageGenerations[nextPage], new int[EntReg.PageSize]);

            if (nextPage >= EntReg.PageLiveBits.Length)
                EntReg.Grow(ref EntReg.PageLiveBits, EntReg.PageLiveBits.Length * 2);

            Volatile.Write(ref EntReg.PageLiveBits[nextPage], new ulong[EntReg.PageLiveWords]);

            foreach (var field in EntReg.Fields)
                field.ExpandCapacity();

            return nextPage;
        }
    }

    private int TryAllocFromCurrentPage()
    {
        while (true)
        {
            long cursor = Volatile.Read(ref pageCursor);
            int current = (int)cursor;
            int limit = (int)(cursor >> 32);

            if (current >= limit)
                return -1;

            if (Interlocked.CompareExchange(ref pageCursor, cursor + 1, cursor) == cursor)
                return current;
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static long PackCursor(int next, int limit) => ((long)(uint)limit << 32) | (uint)next;

    internal void Add(int index) => free.Add(index);

    internal void RegisterArchGroup(EntArchGroupOps group) => archGroups.Add(group);

    internal void RemoveArchetypal(EntMut ent)
    {
        foreach (EntArchGroupOps group in archGroups)
            group.Remove(ent);
    }

    internal void VisitArchetypal(Ent ent, IEntVisitor visitor)
    {
        foreach (EntArchGroupOps group in archGroups)
            group.Visit(ent, visitor);
    }

    internal bool TryMutateArchetypal<TEnt>(TEnt ent, IEntMutator mutator) where TEnt : IEntMut
    {
        foreach (EntArchGroupOps group in archGroups)
        {
            if (group.TryMutate(ent, mutator))
                return true;
        }

        return false;
    }

    internal void ClearArchetypal()
    {
        foreach (EntArchGroupOps group in archGroups)
            group.ClearAlloc(allocatorIndex);
        archGroups.Clear();
    }

    internal void Clear()
    {
        pages.Clear();
        free.Clear();
        archGroups.Clear();
        Volatile.Write(ref pageCursor, 0);
    }
}
