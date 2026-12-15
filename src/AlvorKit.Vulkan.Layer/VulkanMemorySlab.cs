namespace AlvorKit;

/// <summary>Tracks a single native <see cref="VkDeviceMemory"/> slab and its coalesced free-span list.</summary>
/// <param name="info">Immutable native memory metadata for this block.</param>
internal class VulkanMemorySlab(VulkanMemorySlabInfo info)
{
    private readonly List<FreeSpan> freeSpans = info.IsDedicated ? [] : [new(0UL, info.Size)];
    private ulong usedBytes = info.IsDedicated ? info.Size : 0UL;

    /// <summary>Gets the immutable native memory metadata for this block.</summary>
    internal VulkanMemorySlabInfo Info => info;
    /// <summary>Gets the total bytes currently sub-allocated inside this block.</summary>
    internal ulong UsedBytes => usedBytes;

    /// <summary>Attempts to sub-allocate an aligned slice of <paramref name="size"/> bytes from this slab.</summary>
    internal bool TryAllocate(ulong size, ulong alignment, out ulong offset)
    {
        for (var i = 0; i < freeSpans.Count; i++)
        {
            var span = freeSpans[i];
            var aligned = AlignUp(span.Offset, alignment);
            var padding = aligned - span.Offset;

            if (padding > span.Size || span.Size - padding < size)
                continue;

            var end = aligned + size;
            var spanEnd = span.Offset + span.Size;
            freeSpans.RemoveAt(i);

            if (end < spanEnd)
                freeSpans.Insert(i, new(end, spanEnd - end));

            if (padding > 0)
                freeSpans.Insert(i, new(span.Offset, padding));

            usedBytes += size;
            offset = aligned;
            return true;
        }

        offset = 0;
        return false;
    }

    /// <summary>Returns a previously sub-allocated slice to this slab and coalesces adjacent free spans.</summary>
    internal void Free(ulong offset, ulong size)
    {
        var insertAt = 0;

        while (insertAt < freeSpans.Count && freeSpans[insertAt].Offset < offset)
            insertAt++;

        freeSpans.Insert(insertAt, new(offset, size));
        usedBytes = usedBytes >= size ? usedBytes - size : 0UL;

        if (insertAt + 1 < freeSpans.Count)
        {
            var curr = freeSpans[insertAt];
            var next = freeSpans[insertAt + 1];

            if (curr.Offset + curr.Size == next.Offset)
            {
                freeSpans[insertAt] = new(curr.Offset, curr.Size + next.Size);
                freeSpans.RemoveAt(insertAt + 1);
            }
        }

        if (insertAt > 0)
        {
            var prev = freeSpans[insertAt - 1];
            var curr = freeSpans[insertAt];

            if (prev.Offset + prev.Size == curr.Offset)
            {
                freeSpans[insertAt - 1] = new(prev.Offset, prev.Size + curr.Size);
                freeSpans.RemoveAt(insertAt);
            }
        }
    }

    private static ulong AlignUp(ulong value, ulong alignment)
    {
        var remainder = value % alignment;
        return remainder == 0 ? value : value + (alignment - remainder);
    }

    private readonly record struct FreeSpan(ulong Offset, ulong Size);
}
