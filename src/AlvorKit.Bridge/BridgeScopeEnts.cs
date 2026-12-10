namespace AlvorKit;

/// <summary>Wire-safe snapshot of a tracked scope's ECS arenas, bags, component histogram, and filtered Ents.</summary>
/// <param name="ScopeId">Tracked injector scope identifier.</param>
/// <param name="ScopeType">Full CLR name of the inspected scope type.</param>
/// <param name="ScopeLabel">Optional diagnostic label attached to the scope.</param>
/// <param name="Lifecycle">Lifecycle state name (Active, Ending, or Ended).</param>
/// <param name="PlayerEntId">Bridge identifier of the active player Ent in this scope, if reported.</param>
/// <param name="HasSpatial">Whether a registered <see cref="IBridgeSpatialView"/> provides 3D camera data for this scope.</param>
/// <param name="HasUi">Whether this scope or an active ancestor exposes live UI inspection.</param>
/// <param name="HasFrameCapture">Whether a framebuffer snapshot adapter is available for backdrop rendering.</param>
/// <param name="HasGpu">Whether this scope directly owns inspectable GPU resource layers.</param>
/// <param name="Sections">Custom runtime inspection sections available on this scope.</param>
/// <param name="Categories">Distinct Ent category tokens present in this scope ordered by descending relevance.</param>
/// <param name="Arenas">Ordered summary of <see cref="IEntArena"/> services owned by the scope.</param>
/// <param name="Bags">Ordered summary of <see cref="IEntIdxBag"/> services owned by the scope.</param>
/// <param name="Components">Component prevalence histogram across the scanned Ents, sorted by descending count.</param>
/// <param name="TotalLive">Total unique live Ents scanned before component and text filters.</param>
/// <param name="Matched">Total Ents matching the active query filters.</param>
/// <param name="Offset">Zero-based start index of the returned page.</param>
/// <param name="Limit">Maximum number of Ents requested for this page.</param>
/// <param name="Ents">Paginated Ent summaries matching the request.</param>
public record BridgeScopeEnts(
    long ScopeId,
    string ScopeType,
    string? ScopeLabel,
    string Lifecycle,
    string? PlayerEntId,
    bool HasSpatial,
    bool HasUi,
    bool HasFrameCapture,
    bool HasGpu,
    BridgeSectionInfo[] Sections,
    string[] Categories,
    BridgeArenaInfo[] Arenas,
    BridgeBagInfo[] Bags,
    BridgeComponentCount[] Components,
    int TotalLive,
    int Matched,
    int Offset,
    int Limit,
    BridgeEntSummary[] Ents);
