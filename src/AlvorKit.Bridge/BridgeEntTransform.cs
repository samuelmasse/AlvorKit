namespace AlvorKit;

/// <summary>World-space position, optional facing direction, and bounding volume for one Ent in AlvorBridge spatial views.</summary>
/// <param name="Position">World-space center position used for projection and distance.</param>
/// <param name="Forward">Optional unit facing direction vector.</param>
/// <param name="Radius">Bounding radius in world units for picking and wireframe display.</param>
/// <param name="WorldBox">Optional world-space axis-aligned bounding box.</param>
public readonly record struct BridgeEntTransform(
    Vec3 Position,
    Vec3? Forward,
    float Radius,
    Box3? WorldBox);
