namespace AlvorKit;

/// <summary>Zero-allocation visitor contract for traversing <see cref="Bvh3{T}"/> leaves.</summary>
public interface IBvh3Visitor<T>
{
    /// <summary>Visits one item whose bounding box overlaps the active query region.</summary>
    void Visit(in Bvh3Item<T> item);
}
