namespace AlvorKit;

public static class UiSyntax
{
    public static EntMut NodeC(EntMut parent) => parent.UiRoot.Alloc();

    public static EntMutator<EntMut> Node(EntMut parent)
    {
        var val = parent.UiRoot.Alloc();
        NodesAdd(parent, val);
        return val.Mutate();
    }

    public static EntMutator<EntMut> Node(EntMut parent, out EntMut val)
    {
        val = parent.UiRoot.Alloc();
        NodesAdd(parent, val);
        return val.Mutate();
    }

    public static EntMutator<EntMut> NodeS(EntMut parent)
    {
        var val = parent.UiRoot.Alloc();
        val.UiParent = parent;
        val.UiStackEntry = val;
        parent.UiNodeStack = Append(parent.UiRoot.Allocator, parent.UiNodeStack, val);
        return val.Mutate();
    }

    /// <summary>Creates a non-interactive proportional spacer under <paramref name="parent"/>.</summary>
    public static EntMutator<EntMut> Spacer(EntMut parent) => Node(parent).Spacer();

    /// <summary>Creates a non-interactive proportional spacer under <paramref name="parent"/> and outputs it.</summary>
    public static EntMutator<EntMut> Spacer(EntMut parent, out EntMut val) => Node(parent, out val).Spacer();

    public static Span<EntMut> Nodes(EntMut parent) => Used(parent.UiRoot.Allocator, parent.UiNodes);

    public static void NodesClear(EntMut parent)
    {
        foreach (ref var child in Nodes(parent))
            child.UiParent = default;

        parent.UiNodes = parent.UiNodes with { Count = 0 };
    }

    public static int NodesCount(EntMut parent) => parent.UiNodes.Count;

    /// <summary>Gets the current parent node of <paramref name="child"/>, or default when unattached or root.</summary>
    public static EntMut NodeParent(EntMut child) => child.UiParent;

    /// <summary>Returns whether <paramref name="node"/> is equal to or nested beneath <paramref name="ancestor"/>.</summary>
    public static bool NodeIsDescendantOf(EntMut node, EntMut ancestor)
    {
        var current = node;

        while (current != default && current.IsAlive)
        {
            if (current == ancestor)
                return true;

            current = current.UiParent;
        }

        return false;
    }

    public static void NodesAdd(EntMut parent, EntMut child)
    {
        child.UiParent = parent;
        child.UiStackEntry = default;
        parent.UiNodes = Append(parent.UiRoot.Allocator, parent.UiNodes, child);
    }

    /// <summary>Retains keyed views under a parent dedicated exclusively to this collection's children.</summary>
    public static UiChildren<TKey, T> NodesFor<TKey, T>(
        EntMut parent, Func<T, TKey> key, Func<EntMut, UiView<T>> create) where TKey : notnull => new(parent, key, create);

    public static bool NodesRemove(EntMut parent, EntMut child)
    {
        var slot = parent.UiNodes;
        var span = Used(parent.UiRoot.Allocator, slot);
        var index = span.IndexOf(child);
        if (index < 0)
            return false;

        parent.UiNodes = RemoveAt(parent.UiRoot.Allocator, slot, index);
        child.UiParent = default;

        return true;
    }

    public static void NodesRemoveAt(EntMut parent, int index)
    {
        Nodes(parent)[index].UiParent = default;
        parent.UiNodes = RemoveAt(parent.UiRoot.Allocator, parent.UiNodes, index);
    }

    public static Span<EntMut> NodeStack(EntMut parent) => Used(parent.UiRoot.Allocator, parent.UiNodeStack);

    public static int NodeStackCount(EntMut parent) => parent.UiNodeStack.Count;

    public static EntMut NodeStackPop(EntMut parent)
    {
        var slot = parent.UiNodeStack;
        var lastIndex = slot.Count - 1;
        var span = parent.UiRoot.Allocator.Span(slot);

        var val = span[lastIndex];
        val.UiParent = default;
        span[lastIndex] = default;
        parent.UiNodeStack = slot with { Count = lastIndex };

        return val;
    }

    public static bool NodeStackTryPeek(EntMut parent, out EntMut child)
    {
        var slot = parent.UiNodeStack;
        if (slot.Count == 0)
        {
            child = default;
            return false;
        }

        child = parent.UiRoot.Allocator.Span(slot)[slot.Count - 1];
        return true;
    }

    private static Span<EntMut> Used(NodeArrayAllocator pool, NodeArray slot) => pool.Span(slot)[..slot.Count];

    private static NodeArray Append(NodeArrayAllocator pool, NodeArray slot, EntMut value)
    {
        var capacity = slot.Rank == 0 ? 0 : pool.BlockSize(slot.Rank);
        if (slot.Count >= capacity)
            slot = Promote(pool, slot);

        pool.Span(slot)[slot.Count] = value;
        return slot with { Count = slot.Count + 1 };
    }

    private static NodeArray RemoveAt(NodeArrayAllocator pool, NodeArray slot, int index)
    {
        var span = Used(pool, slot);
        span[(index + 1)..].CopyTo(span[index..]);
        var newCount = slot.Count - 1;
        span[newCount] = default;
        return slot with { Count = newCount };
    }

    private static NodeArray Promote(NodeArrayAllocator pool, NodeArray slot)
    {
        var newRank = slot.Rank == 0 ? 1 : slot.Rank + 1;
        var newSlot = pool.Alloc(newRank);

        if (slot.Rank != 0)
        {
            Used(pool, slot).CopyTo(pool.Span(newSlot));
            pool.Free(slot);
        }

        return newSlot with { Count = slot.Count };
    }
}
