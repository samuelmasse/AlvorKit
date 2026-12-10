namespace AlvorKit;

/// <summary>Wire-safe 3D spatial snapshot for a tracked scope's Player POV, Freecam, and Top-Down views.</summary>
/// <param name="ScopeId">Tracked injector scope identifier.</param>
/// <param name="ScopeType">Full CLR name of the inspected scope type.</param>
/// <param name="ScopeLabel">Optional diagnostic label attached to the scope.</param>
/// <param name="Lifecycle">Lifecycle state name (Active, Ending, or Ended).</param>
/// <param name="HasCamera">Whether a registered <see cref="IBridgeSpatialView"/> supplied an active camera pose.</param>
/// <param name="HasFrameCapture">Whether live framebuffer backdrop snapshots are available.</param>
/// <param name="Camera">Active 3D camera pose when <paramref name="HasCamera"/> is true.</param>
/// <param name="Bags">Scoped <see cref="IEntIdxBag"/> services available for filtering.</param>
/// <param name="Categories">Distinct Ent categories present in this spatial snapshot ordered by descending relevance.</param>
/// <param name="TotalCount">Total spatial Ents before query filters.</param>
/// <param name="Ents">Filtered spatial Ents ordered by descending relevance and ascending distance.</param>
public record BridgeSpatialSnapshot(
    long ScopeId,
    string ScopeType,
    string? ScopeLabel,
    string Lifecycle,
    bool HasCamera,
    bool HasFrameCapture,
    BridgeSpatialCamera? Camera,
    BridgeBagInfo[] Bags,
    string[] Categories,
    int TotalCount,
    BridgeSpatialEnt[] Ents);
