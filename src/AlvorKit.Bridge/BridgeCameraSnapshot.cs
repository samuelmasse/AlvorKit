namespace AlvorKit;

/// <summary>Read-only player or active camera snapshot captured on the game thread for AlvorBridge spatial views.</summary>
/// <param name="Position">Camera eye position in world coordinates.</param>
/// <param name="Forward">Unit forward look direction in world coordinates.</param>
/// <param name="Up">Unit camera up vector in world coordinates.</param>
/// <param name="WorldUp">World vertical up axis (for example, (0, 0, 1) for Z-up or (0, 1, 0) for Y-up).</param>
/// <param name="VerticalFovRadians">Vertical field of view in radians.</param>
/// <param name="ViewportWidth">Active drawable viewport width in pixels.</param>
/// <param name="ViewportHeight">Active drawable viewport height in pixels.</param>
/// <param name="PlayerEnt">Optional local player Ent associated with this scope.</param>
public readonly record struct BridgeCameraSnapshot(
    Vec3 Position,
    Vec3 Forward,
    Vec3 Up,
    Vec3 WorldUp,
    float VerticalFovRadians,
    int ViewportWidth,
    int ViewportHeight,
    Ent? PlayerEnt);
