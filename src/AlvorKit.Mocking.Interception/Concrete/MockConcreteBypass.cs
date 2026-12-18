namespace AlvorKit;

/// <summary>
/// Owns thread-local one-shot re-entry bypass entries so partial mocks and passthrough setups can
/// invoke untouched original callee IL without suppressing nested or recursive mocked calls.
/// </summary>
internal static class MockConcreteBypass
{
    [ThreadStatic]
    private static BypassEntry[]? stack;

    [ThreadStatic]
    private static int depth;

    /// <summary>Pushes one one-shot bypass entry and returns the prior depth token for cleanup.</summary>
    internal static int Push(ulong slotId, object? receiver)
    {
        var entries = stack;
        int current = depth;

        if (entries == null)
        {
            entries = new BypassEntry[8];
            stack = entries;
        }
        else if (current == entries.Length)
        {
            var grown = new BypassEntry[entries.Length * 2];
            entries.AsSpan().CopyTo(grown);
            entries = grown;
            stack = entries;
        }

        entries[current] = new(slotId, receiver);
        depth = current + 1;
        return current;
    }

    /// <summary>
    /// Consumes the top bypass entry when it matches the active re-entering callee and receiver.
    /// </summary>
    internal static bool TryConsume(ulong slotId, object? receiver)
    {
        int current = depth;

        if (current == 0)
            return false;

        var entries = stack;

        if (entries == null)
            return false;

        ref BypassEntry top = ref entries[current - 1];

        if (top.SlotId != slotId || !ReferenceEquals(top.Receiver, receiver))
            return false;

        top = default;
        depth = current - 1;
        return true;
    }

    /// <summary>Restores the thread-local stack depth if an entry was not consumed before exit.</summary>
    internal static void Pop(int expectedDepth)
    {
        var entries = stack;

        if (entries == null)
            return;

        while (depth > expectedDepth)
        {
            depth--;
            entries[depth] = default;
        }
    }

    private readonly record struct BypassEntry(ulong SlotId, object? Receiver);
}
