namespace AlvorKit;

public readonly struct EntArena : IEntMutableArena, IDisposable
{
    private readonly int index;
    private readonly int generation;

    internal int Index => index;
    internal int Generation => generation;
    internal int Capacity => IsAlive ? Allocator.Capacity : 0;
    internal int Free => IsAlive ? Allocator.Free : 0;
    internal EntAllocator Allocator => EntReg.Allocators[index];
    internal EntRegView Registry => EntReg.View;
    public bool IsAlive => index != 0 && EntReg.Allocators[index].Generation == generation;
    public int Allocated => Capacity - Free;

    /// <inheritdoc />
    public EntEnumerable Ents
    {
        get
        {
            if (!IsAlive)
                throw new EntArenaDisposedException();

            return new(this);
        }
    }

    public EntArena()
    {
        if (!EntReg.FreeAllocators.TryTake(out index))
        {
            lock (EntReg.Lock)
            {
                index = EntReg.NextAllocator++;

                if (index >= EntReg.Allocators.Length)
                    EntReg.Grow(ref EntReg.Allocators, EntReg.Allocators.Length * 2);

                Volatile.Write(ref EntReg.Allocators[index], new(index));
            }
        }

        generation = Allocator.Generation;
    }

    public EntPtr Alloc()
    {
        if (!IsAlive)
            throw new EntArenaDisposedException();

        return new(index);
    }

    /// <summary>Begins allocation of an Ent directly in one final archetypal shape.</summary>
    public EntArchCreate<A> AllocArchetypal<A>()
    {
        if (!IsAlive)
            throw new EntArenaDisposedException();

        return new(this);
    }

    /// <summary>Begins an alloc-scoped archetypal query for group <typeparamref name="A"/>.</summary>
    public EntArchQuery<A> QueryArchetypal<A>()
    {
        if (!IsAlive)
            throw new EntArenaDisposedException();

        return new(this);
    }

    /// <summary>Returns whether <paramref name="ent"/> is currently alive and owned by this arena.</summary>
    internal bool Owns(Ent ent) => IsAlive && ent.IsAlive && EntReg.PageAllocators[ent.PageIndex] == index;

    /// <inheritdoc />
    public bool TryMutate(Ent ent, IEntMutator mutator)
    {
        if (!Owns(ent))
            return false;

        return EntMutate.TryMutate(new EntMut(ent.Index, ent.Generation), mutator);
    }

    /// <inheritdoc />
    public bool TryDispose(Ent ent)
    {
        if (!Owns(ent))
            return false;

        new EntPtr(new EntMut(ent.Index, ent.Generation)).Dispose();
        return true;
    }

    public void Dispose()
    {
        if (!IsAlive)
            return;

        lock (Allocator)
        {
            if (!IsAlive)
                return;

            Allocator.ClearArchetypal();
            for (int i = Allocator.Pages.Length - 1; i >= 0; i--)
                ReleasePage(Allocator.Pages[i]);

            Allocator.Clear();
            Allocator.Generation++;
            EntReg.FreeAllocators.Add(index);
        }
    }

    private void ReleasePage(int pageIndex)
    {
        BumpPageGenerations(pageIndex);
        EntReg.PageLiveBits[pageIndex].AsSpan().Clear();

        foreach (var field in EntReg.PageFields.Fields(pageIndex))
            field.ResetPage(pageIndex);

        EntReg.PageFields.Clear(pageIndex);
        EntReg.PageRefFields.Clear(pageIndex);

        lock (EntReg.Lock)
            Volatile.Write(ref EntReg.PageAllocators[pageIndex], -1);

        BumpPageGenerations(pageIndex);

        EntReg.FreePages.Add(pageIndex);
    }

    private void BumpPageGenerations(int pageIndex)
    {
        var gens = EntReg.PageGenerations[pageIndex];
        for (int j = 0; j < gens.Length; j++)
            gens[j]++;
    }
}
