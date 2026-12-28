namespace AlvorKit;

/// <summary>Built-in zero-allocation ray visitors for <see cref="Bvh3{T}"/> convenience queries.</summary>
internal struct Bvh3NearestRayVisitor<T> : IBvh3RayVisitor<T>
{
    private Bvh3RayHit<T> best;
    private bool found;

    internal readonly bool Found => found;

    internal readonly Bvh3RayHit<T> Best => best;

    public void Visit(in Bvh3Item<T> item, float entryDistance, ref float maxDistance)
    {
        if (found && entryDistance >= best.Distance)
            return;

        best = new(entryDistance, item);
        found = true;
        maxDistance = entryDistance;
    }
}

/// <summary>Filtered nearest-hit ray visitor for <see cref="Bvh3{T}"/>.</summary>
internal struct Bvh3FilteredNearestRayVisitor<T>(Func<T, bool> predicate) : IBvh3RayVisitor<T>
{
    private readonly Func<T, bool> predicate = predicate;
    private Bvh3RayHit<T> best;
    private bool found;

    internal readonly bool Found => found;

    internal readonly Bvh3RayHit<T> Best => best;

    public void Visit(in Bvh3Item<T> item, float entryDistance, ref float maxDistance)
    {
        if ((found && entryDistance >= best.Distance) || !predicate(item.Value))
            return;

        best = new(entryDistance, item);
        found = true;
        maxDistance = entryDistance;
    }
}

/// <summary>Collects broad-phase ray hits into a caller-owned span.</summary>
internal ref struct Bvh3SpanRayVisitor<T>(Span<Bvh3RayHit<T>> buffer) : IBvh3RayVisitor<T>
{
    private readonly Span<Bvh3RayHit<T>> buffer = buffer;
    private int count;

    internal readonly int Count => count;

    public void Visit(in Bvh3Item<T> item, float entryDistance, ref float maxDistance)
    {
        if (count < buffer.Length)
            buffer[count++] = new(entryDistance, item);
    }
}
