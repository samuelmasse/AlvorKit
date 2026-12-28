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
        var collector = new Bvh3SpanCollector<T>(results);
        Query(bounds, ref collector);
        return collector.Count;
    }

    /// <summary>Invokes <paramref name="onItem"/> for every item whose bounds intersect <paramref name="bounds"/>.</summary>
    public void Query(Box3 bounds, Action<T> onItem)
    {
        var visitor = new Bvh3ActionVisitor<T>(onItem);
        Query(bounds, ref visitor);
    }

    /// <summary>Invokes <paramref name="onItem"/> for intersecting items accepted by <paramref name="predicate"/>.</summary>
    public void Query(Box3 bounds, Func<T, bool> predicate, Action<T> onItem)
    {
        var visitor = new Bvh3FilteredActionVisitor<T>(predicate, onItem);
        Query(bounds, ref visitor);
    }

    /// <summary>Traverses item bounds intersected by <paramref name="ray"/> in nearest-first child order without allocating.</summary>
    public void Raycast<TVisitor>(Ray3 ray, float maxDistance, ref TVisitor visitor)
        where TVisitor : struct, IBvh3RayVisitor<T>, allows ref struct
    {
        if (nodes.Length == 0 || maxDistance < 0f)
            return;

        var invDir = Bvh3Ray.Reciprocal(ray.Direction);

        if (!Bvh3Ray.TryIntersectBox(ray, invDir, nodes[0].Bounds, maxDistance, out var rootDist))
            return;

        Span<int> nodeStack = stackalloc int[64];
        Span<float> distStack = stackalloc float[64];
        var top = 0;
        nodeStack[top] = 0;
        distStack[top++] = rootDist;

        while (top > 0)
        {
            var entry = distStack[--top];
            var nodeIndex = nodeStack[top];

            if (entry > maxDistance)
                continue;

            ref readonly var node = ref nodes[nodeIndex];

            if (node.Left >= 0)
            {
                var hitLeft = Bvh3Ray.TryIntersectBox(ray, invDir, nodes[node.Left].Bounds, maxDistance, out var leftDist);
                var hitRight = Bvh3Ray.TryIntersectBox(ray, invDir, nodes[node.Right].Bounds, maxDistance, out var rightDist);

                if (hitLeft && hitRight)
                {
                    if (top + 2 <= nodeStack.Length)
                    {
                        var leftNearer = leftDist <= rightDist;
                        nodeStack[top] = leftNearer ? node.Right : node.Left;
                        distStack[top++] = leftNearer ? rightDist : leftDist;
                        nodeStack[top] = leftNearer ? node.Left : node.Right;
                        distStack[top++] = leftNearer ? leftDist : rightDist;
                    }
                }
                else if (hitLeft && top < nodeStack.Length)
                {
                    nodeStack[top] = node.Left;
                    distStack[top++] = leftDist;
                }
                else if (hitRight && top < nodeStack.Length)
                {
                    nodeStack[top] = node.Right;
                    distStack[top++] = rightDist;
                }

                continue;
            }

            var end = node.Start + node.Count;

            for (var i = node.Start; i < end; i++)
            {
                ref readonly var item = ref items[i];

                if (Bvh3Ray.TryIntersectBox(ray, invDir, item.Bounds, maxDistance, out var itemDist))
                    visitor.Visit(in item, itemDist, ref maxDistance);
            }
        }
    }

    /// <summary>Finds the nearest item bounding box intersected by <paramref name="ray"/> within <paramref name="maxDistance"/>.</summary>
    public bool Raycast(Ray3 ray, float maxDistance, out Bvh3RayHit<T> hit)
    {
        var visitor = new Bvh3NearestRayVisitor<T>();
        Raycast(ray, maxDistance, ref visitor);
        hit = visitor.Best;
        return visitor.Found;
    }

    /// <summary>Finds the nearest item accepted by <paramref name="predicate"/> intersected by <paramref name="ray"/>.</summary>
    public bool Raycast(Ray3 ray, float maxDistance, Func<T, bool> predicate, out Bvh3RayHit<T> hit)
    {
        var visitor = new Bvh3FilteredNearestRayVisitor<T>(predicate);
        Raycast(ray, maxDistance, ref visitor);
        hit = visitor.Best;
        return visitor.Found;
    }

    /// <summary>Collects intersecting item bounding boxes sorted by ascending entry distance into <paramref name="results"/>.</summary>
    public int Raycast(Ray3 ray, float maxDistance, Span<Bvh3RayHit<T>> results)
    {
        var visitor = new Bvh3SpanRayVisitor<T>(results);
        Raycast(ray, maxDistance, ref visitor);
        var count = visitor.Count;

        if (count > 1)
            results[..count].Sort((a, b) => a.Distance.CompareTo(b.Distance));

        return count;
    }

    private int Build(List<Node> builder, int start, int count)
    {
        var bounds = Box3.Empty;

        for (var i = start; i < start + count; i++)
            bounds = bounds.Including(items[i].Bounds);

        var index = builder.Count;
        builder.Add(new() { Bounds = bounds, Start = start, Count = count, Left = -1, Right = -1 });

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
}
