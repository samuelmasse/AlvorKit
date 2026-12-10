namespace AlvorKit;

/// <summary>Wire-safe 3D camera pose reported for a scope's spatial viewport.</summary>
/// <param name="Position">Camera eye position [x, y, z] in world units.</param>
/// <param name="Forward">Unit forward look direction [x, y, z].</param>
/// <param name="Up">Unit camera-local up axis [x, y, z].</param>
/// <param name="WorldUp">Unit world vertical axis [x, y, z] (Z-up or Y-up).</param>
/// <param name="FovY">Vertical field of view in radians.</param>
/// <param name="ViewportWidth">Active framebuffer width in pixels.</param>
/// <param name="ViewportHeight">Active framebuffer height in pixels.</param>
/// <param name="PlayerEntId">Bridge identifier of the active player Ent, if available.</param>
public record BridgeSpatialCamera(
    float[] Position,
    float[] Forward,
    float[] Up,
    float[] WorldUp,
    float FovY,
    int ViewportWidth,
    int ViewportHeight,
    string? PlayerEntId);
