namespace AlvorKit;

/// <summary>Wire-safe 3D spatial marker and frustum projection for one live Ent.</summary>
/// <param name="Id">Bridge-assigned opaque Ent identifier.</param>
/// <param name="Label">Concise human-readable name or tag.</param>
/// <param name="Kind">Concise role or object kind.</param>
/// <param name="Subtitle">Optional runtime status summary (health, ammo, team).</param>
/// <param name="Category">Coarse grouping token used for filtering and color-coding.</param>
/// <param name="Relevance">Relevance score where higher values draw and sort ahead of background props.</param>
/// <param name="IsPlayer">Whether this Ent represents the active player.</param>
/// <param name="Position">World-space [x, y, z] center.</param>
/// <param name="Forward">Optional unit world-space [x, y, z] facing direction.</param>
/// <param name="Radius">Approximate bounding sphere radius in world units.</param>
/// <param name="BoxMin">Optional world-space AABB minimum [x, y, z].</param>
/// <param name="BoxMax">Optional world-space AABB maximum [x, y, z].</param>
/// <param name="Distance">Distance in world units from the active camera eye.</param>
/// <param name="InFrustum">Whether the projected center falls within the active camera view frustum.</param>
/// <param name="ScreenX">Normalized [0..1] horizontal screen coordinate in the player camera, or null when behind camera.</param>
/// <param name="ScreenY">Normalized [0..1] vertical screen coordinate (0=top, 1=bottom), or null when behind camera.</param>
/// <param name="Bags">Short names of scoped bags containing this Ent.</param>
/// <param name="Links">Directional Ent references captured from high-relevance Ents.</param>
public record BridgeSpatialEnt(
    string Id,
    string? Label,
    string? Kind,
    string? Subtitle,
    string? Category,
    int Relevance,
    bool IsPlayer,
    float[] Position,
    float[]? Forward,
    float Radius,
    float[]? BoxMin,
    float[]? BoxMax,
    float Distance,
    bool InFrustum,
    float? ScreenX,
    float? ScreenY,
    string[] Bags,
    BridgeSpatialLink[] Links);
