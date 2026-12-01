namespace AlvorKit;

/// <summary>Flat-array bounding volume hierarchy for allocation-free 3D broad-phase spatial queries.</summary>
public class Bvh3<T>
{
    private const int LeafCapacity = 8;

    private readonly Bvh3Item<T>[] items;
    private readonly Node[] nodes;

    /// <summary>Gets the number of indexed items.</summary>
    public int Count => items.Length;

    /// <summary>Gets the root bounding box enclosing every indexed item, or <see cref="Box3.Empty"/> when empty.</summary>
    public Box3 Bounds => nodes.Length > 0 ? nodes[0].Bounds : Box3.Empty;

    /// <summary>Builds a flat spatial BVH from the supplied bounding boxes and payloads.</summary>
    public Bvh3(ReadOnlySpan<Bvh3Item<T>> source)
    {
        items = [.. source];

        if (items.Length == 0)
        {
            nodes = [];
            return;
        }

        var builder = new List<Node>(Math.Max(1, items.Length / 4));
        Build(builder, 0, items.Length);
        nodes = [.. builder];
    }

    /// <summary>Visits every item whose bounds intersect <paramref name="bounds"/> without allocating.</summary>
    public void Query<TVisitor>(Box3 bounds, ref TVisitor visitor)
        where TVisitor : struct, IBvh3Visitor<T>, allows ref struct
    {
        if (nodes.Length == 0)
            return;

        Span<int> stack = stackalloc int[64];
        var top = 0;
        stack[top++] = 0;

        while (top > 0)
        {
            ref readonly var node = ref nodes[stack[--top]];

            if (!node.Bounds.Intersects(bounds))
                continue;

            if (node.Left >= 0)
            {
                if (top + 2 <= stack.Length)
                {
                    stack[top++] = node.Right;
                    stack[top++] = node.Left;
                }

                continue;
            }

            var end = node.Start + node.Count;

            for (var i = node.Start; i < end; i++)
            {
                ref readonly var item = ref items[i];

                if (item.Bounds.Intersects(bounds))
                    visitor.Visit(in item);
            }
        }
    }

    /// <summary>Copies payloads of intersecting items into <paramref name="results"/> and returns the count written.</summary>
    public int Query(Box3 bounds, Span<T> results)
    {
        var collector = new SpanCollector(results);
        Query(bounds, ref collector);
        return collector.Count;
    }

    /// <summary>Invokes <paramref name="onItem"/> for every item whose bounds intersect <paramref name="bounds"/>.</summary>
    public void Query(Box3 bounds, Action<T> onItem)
    {
        var visitor = new ActionVisitor(onItem);
        Query(bounds, ref visitor);
    }

    /// <summary>Invokes <paramref name="onItem"/> for intersecting items accepted by <paramref name="predicate"/>.</summary>
    public void Query(Box3 bounds, Func<T, bool> predicate, Action<T> onItem)
    {
        var visitor = new FilteredActionVisitor(predicate, onItem);
        Query(bounds, ref visitor);
    }

    private int Build(List<Node> builder, int start, int count)
    {
        var bounds = Box3.Empty;

        for (var i = start; i < start + count; i++)
            bounds = bounds.Including(items[i].Bounds);

        var index = builder.Count;
        builder.Add(new()
        {
            Bounds = bounds,
            Start = start,
            Count = count,
            Left = -1,
            Right = -1,
        });

        if (count <= LeafCapacity)
            return index;

        var size = bounds.Size;
        var axis = size.X >= size.Y && size.X >= size.Z ? 0 : size.Y >= size.Z ? 1 : 2;
        items.AsSpan(start, count).Sort((a, b) => a.Bounds.Center[axis].CompareTo(b.Bounds.Center[axis]));
        var half = count / 2;
        var left = Build(builder, start, half);
        var right = Build(builder, start + half, count - half);
        var node = builder[index];
        node.Left = left;
        node.Right = right;
        builder[index] = node;
        return index;
    }

    private struct Node
    {
        public Box3 Bounds;
        public int Start;
        public int Count;
        public int Left;
        public int Right;
    }

    private ref struct SpanCollector(Span<T> buffer) : IBvh3Visitor<T>
    {
        private readonly Span<T> buffer = buffer;
        private int count;

        public readonly int Count => count;

        public void Visit(in Bvh3Item<T> item)
        {
            if (count < buffer.Length)
                buffer[count++] = item.Value;
        }
    }

    private readonly struct ActionVisitor(Action<T> onItem) : IBvh3Visitor<T>
    {
        public void Visit(in Bvh3Item<T> item) => onItem(item.Value);
    }

    private readonly struct FilteredActionVisitor(Func<T, bool> predicate, Action<T> onItem) : IBvh3Visitor<T>
    {
        public void Visit(in Bvh3Item<T> item)
        {
            if (predicate(item.Value))
                onItem(item.Value);
        }
    }
}
