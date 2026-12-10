namespace AlvorKit;

/// <summary>Per-request immutable scan parameters shared across arena and bag passes.</summary>
internal record BridgeEntScanContext(
    InjectorScope Scope,
    long ScopeId,
    List<(string Name, Type Type, string FullName, IEntArena Arena)> Arenas,
    List<(Type Type, string ShortName, IEntIdxBag Bag)> Bags,
    BridgeEntTable EntTable,
    BridgeExtensions Extensions,
    BridgeEntQuery Query,
    Ent? PlayerEnt,
    bool HasSpatial,
    IBridgeSpatialView SpatialView,
    Vec3 OriginPos,
    bool NeedsSearch,
    bool NeedsHas,
    bool NeedsVisitEveryEnt,
    BridgeEntSortMode SortMode);
