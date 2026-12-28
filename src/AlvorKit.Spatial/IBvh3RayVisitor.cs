namespace AlvorKit;

/// <summary>Zero-allocation visitor contract for ray traversal over <see cref="Bvh3{T}"/> leaves.</summary>
public interface IBvh3RayVisitor<T>
{
    /// <summary>
    /// Visits one item whose bounding box intersects the active ray at <paramref name="entryDistance"/>.
    /// Narrow-phase implementations may tighten <paramref name="maxDistance"/> to prune farther BVH branches.
    /// </summary>
    void Visit(in Bvh3Item<T> item, float entryDistance, ref float maxDistance);
}
