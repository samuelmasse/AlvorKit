namespace AlvorKit;

/// <summary>Wire-safe detailed inspection snapshot of one live Ent and all of its present components.</summary>
/// <param name="ScopeId">Tracked injector scope identifier.</param>
/// <param name="Id">Bridge-assigned opaque Ent identifier.</param>
/// <param name="Label">Concise human-readable name or tag derived from this Ent's components or describer, if any.</param>
/// <param name="Kind">Concise role or object kind derived from this Ent's components, bags, or describer, if any.</param>
/// <param name="Subtitle">Optional compact runtime state summary such as health, ammo, or team.</param>
/// <param name="Category">Optional coarse grouping token for filtering and color-coding.</param>
/// <param name="Relevance">Sorting priority reported for this Ent.</param>
/// <param name="IsPlayer">Whether this Ent is the active player reported by a spatial view adapter.</param>
/// <param name="Position">Optional world-space [x, y, z] position when a spatial view is attached.</param>
/// <param name="Forward">Optional unit world-space [x, y, z] facing vector when available.</param>
/// <param name="Radius">Optional approximate bounding sphere radius when available.</param>
/// <param name="Alive">Whether the Ent was alive when this snapshot was captured.</param>
/// <param name="ArenaName">Human-readable name of the owning arena, if known.</param>
/// <param name="ArenaType">Full CLR name of the owning arena service, if known.</param>
/// <param name="Summary">Human-readable <c>Ent.ToString()</c> summary.</param>
/// <param name="Bags">Short names of scoped <see cref="IEntIdxBag"/> services currently containing this Ent.</param>
/// <param name="ComponentCount">Number of user-visible components present on this Ent.</param>
/// <param name="Components">Sorted component entries with formatted display text and structured JSON values.</param>
public record BridgeEntDetail(
    long ScopeId,
    string Id,
    string? Label,
    string? Kind,
    string? Subtitle,
    string? Category,
    int Relevance,
    bool IsPlayer,
    float[]? Position,
    float[]? Forward,
    float? Radius,
    bool Alive,
    string? ArenaName,
    string? ArenaType,
    string Summary,
    string[] Bags,
    int ComponentCount,
    BridgeEntComponentInfo[] Components);
