namespace AlvorKit;

/// <summary>Tracks sparse fields present on each page using copy-on-write arrays for lock-free snapshot reads.</summary>
internal class EntPageFieldMap
{
    private readonly Lock gate = new();

    private EntField[]?[] fields = [];

    /// <summary>Returns an immutable snapshot of fields registered on <paramref name="pageIndex"/>.</summary>
    internal ReadOnlySpan<EntField> Fields(int pageIndex)
    {
        var pages = Volatile.Read(ref fields);

        if ((uint)pageIndex >= (uint)pages.Length)
            return [];

        return Volatile.Read(ref pages[pageIndex]);
    }

    /// <summary>Clears all registered fields for <paramref name="pageIndex"/>.</summary>
    internal void Clear(int pageIndex)
    {
        lock (gate)
        {
            if ((uint)pageIndex >= (uint)fields.Length)
                return;

            Volatile.Write(ref fields[pageIndex], null);
        }
    }

    /// <summary>Appends <paramref name="field"/> to <paramref name="pageIndex"/> via copy-on-write publication.</summary>
    internal void Add(int pageIndex, EntField field)
    {
        lock (gate)
        {
            if (pageIndex >= fields.Length)
                EntReg.Grow(ref fields, (int)System.Numerics.BitOperations.RoundUpToPowerOf2((uint)pageIndex + 1));

            var current = fields[pageIndex];
            EntField[] next;

            if (current == null)
                next = [field];
            else
            {
                next = new EntField[current.Length + 1];
                current.AsSpan().CopyTo(next);
                next[current.Length] = field;
            }

            Volatile.Write(ref fields[pageIndex], next);
        }
    }
}

