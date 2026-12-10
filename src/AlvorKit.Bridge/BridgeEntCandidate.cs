namespace AlvorKit;

/// <summary>Compact value-type ranking entry retained during bounded Top-K ECS scans before page materialization.</summary>
/// <param name="Ent">Matched live Ent handle.</param>
/// <param name="ArenaIndex">Index into the scope's arena list, or -1 when discovered solely via a bag filter.</param>
/// <param name="IsPlayer">Whether this Ent is the active player Ent for the inspected scope.</param>
/// <param name="Relevance">Resolved relevance priority where higher values rank first.</param>
/// <param name="Distance">Distance from the spatial origin when <paramref name="HasDistance"/> is true.</param>
/// <param name="HasDistance">Whether <paramref name="Distance"/> is valid.</param>
/// <param name="Sequence">Monotonic scan order used for deterministic tie-breaking across page boundaries.</param>
internal readonly record struct BridgeEntCandidate(
    Ent Ent,
    int ArenaIndex,
    bool IsPlayer,
    int Relevance,
    float Distance,
    bool HasDistance,
    int Sequence);
