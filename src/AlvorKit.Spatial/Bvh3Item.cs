namespace AlvorKit;

/// <summary>Associates an axis-aligned 3D bounding box with a payload value stored inside a <see cref="Bvh3{T}"/>.</summary>
/// <param name="Bounds">World- or local-space bounding box of the item.</param>
/// <param name="Value">User payload associated with the bounding box.</param>
public readonly record struct Bvh3Item<T>(Box3 Bounds, T Value);
