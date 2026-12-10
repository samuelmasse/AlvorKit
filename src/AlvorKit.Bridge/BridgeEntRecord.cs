namespace AlvorKit;

/// <summary>Cached metadata and preformatted Bridge identifier associated with one live Ent.</summary>
internal record BridgeEntRecord(Ent Ent, string Id, string? ArenaName, string? ArenaType, string? Label, string? Kind);
