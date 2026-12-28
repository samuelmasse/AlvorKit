namespace AlvorKit;

/// <summary>Built-in zero-allocation box-overlap visitors for <see cref="Bvh3{T}"/>.</summary>
internal ref struct Bvh3SpanCollector<T>(Span<T> buffer) : IBvh3Visitor<T>
{
    private readonly Span<T> buffer = buffer;
    private int count;

    internal readonly int Count => count;

    public void Visit(in Bvh3Item<T> item)
    {
        if (count < buffer.Length)
            buffer[count++] = item.Value;
    }
}

/// <summary>Action callback visitor for <see cref="Bvh3{T}"/> box overlap queries.</summary>
internal readonly struct Bvh3ActionVisitor<T>(Action<T> onItem) : IBvh3Visitor<T>
{
    public void Visit(in Bvh3Item<T> item) => onItem(item.Value);
}

/// <summary>Predicate-filtered action visitor for <see cref="Bvh3{T}"/> box overlap queries.</summary>
internal readonly struct Bvh3FilteredActionVisitor<T>(Func<T, bool> predicate, Action<T> onItem) : IBvh3Visitor<T>
{
    public void Visit(in Bvh3Item<T> item)
    {
        if (predicate(item.Value))
            onItem(item.Value);
    }
}
