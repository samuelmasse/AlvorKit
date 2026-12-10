namespace AlvorKit;

/// <summary>Per-scope bidirectional table pairing live Ents with Bridge-owned sequential numeric IDs and cached labels.</summary>
internal class BridgeEntScopeBucket
{
    internal readonly Dictionary<Ent, long> ByEnt = [];
    internal readonly Dictionary<long, BridgeEntRecord> ById = [];
    internal long NextId;
}
