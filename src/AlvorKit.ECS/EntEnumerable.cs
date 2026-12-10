namespace AlvorKit;

/// <summary>Enumerates all live Ents owned by one arena without heap allocation.</summary>
public readonly struct EntEnumerable
{
    private readonly EntArena arena;

    /// <summary>Binds live enumeration to the originating arena's lifetime.</summary>
    internal EntEnumerable(EntArena arena) => this.arena = arena;

    /// <summary>Validates the arena's lifetime once and creates a zero-allocation enumerator over its live Ents.</summary>
    /// <exception cref="EntArenaDisposedException">The enumerable is default or its originating arena was disposed.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Enumerator GetEnumerator()
    {
        if (!arena.IsAlive)
            throw new EntArenaDisposedException();

        return new(arena.Allocator.Pages);
    }

    /// <summary>Scans an arena's owned pages using per-page liveness bitsets.</summary>
    public ref struct Enumerator
    {
        private readonly ReadOnlySpan<int> pages;
        private ulong[]? liveBits;
        private int[]? generations;
        private int pageCursor;
        private int wordIndex;
        private ulong currentWord;
        private Ent current;

        /// <summary>Gets the current live Ent.</summary>
        public readonly Ent Current
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => current;
        }

        internal Enumerator(ReadOnlySpan<int> pages)
        {
            this.pages = pages;
            liveBits = null;
            generations = null;
            pageCursor = -1;
            wordIndex = EntReg.PageLiveWords;
            currentWord = 0;
            current = default;
        }

        /// <summary>Advances to the next live Ent across the arena's allocated pages.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool MoveNext()
        {
            while (true)
            {
                if (currentWord != 0)
                {
                    int bit = BitOperations.TrailingZeroCount(currentWord);
                    currentWord &= currentWord - 1;
                    int subIndex = ((wordIndex - 1) << 6) | bit;
                    int index = (pages[pageCursor] << EntReg.PageBits) | subIndex;
                    current = new(index, generations![subIndex]);
                    return true;
                }

                while (wordIndex < EntReg.PageLiveWords)
                {
                    ulong word = Volatile.Read(ref liveBits![wordIndex]);
                    wordIndex++;

                    if (word != 0)
                    {
                        currentWord = word;
                        break;
                    }
                }

                if (currentWord != 0)
                    continue;

                pageCursor++;

                if (pageCursor >= pages.Length)
                    return false;

                int pageIndex = pages[pageCursor];
                liveBits = EntReg.PageLiveBits[pageIndex];
                generations = EntReg.PageGenerations[pageIndex];
                wordIndex = 0;
            }
        }
    }
}
