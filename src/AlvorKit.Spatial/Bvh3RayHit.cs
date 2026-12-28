namespace AlvorKit;

/// <summary>Broad-phase ray intersection against an item bounding box in a <see cref="Bvh3{T}"/>.</summary>
/// <param name="Distance">Ray parameter where the ray enters the item bounding box, or 0 when starting inside.</param>
/// <param name="Item">Intersected BVH item.</param>
public readonly record struct Bvh3RayHit<T>(float Distance, Bvh3Item<T> Item);
