namespace AlvorKit;

/// <summary>Bounded timeline page of scope lifecycle events returned by /api/timeline.</summary>
/// <param name="LatestSequence">Most recent sequence number recorded by the host, or zero if none.</param>
/// <param name="OldestSequence">Oldest sequence number still retained in the ring buffer, or zero if empty.</param>
/// <param name="Capacity">Maximum number of scope events retained in memory.</param>
/// <param name="Events">Chronological slice of retained events matching the requested cursor.</param>
public record BridgeScopeEventPage(
    long LatestSequence,
    long OldestSequence,
    int Capacity,
    BridgeScopeEvent[] Events);
