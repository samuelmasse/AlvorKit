namespace AlvorKit;

/// <summary>Wire-safe summary row for one live Ent inside a scope's ECS explorer listing.</summary>
/// <param name="Id">Bridge-assigned opaque Ent identifier valid while this Ent remains alive.</param>
/// <param name="Label">Concise human-readable name or tag derived from this Ent's components or describer, if any.</param>
/// <param name="Kind">Concise role or object kind derived from this Ent's components, bags, or describer, if any.</param>
/// <param name="Subtitle">Optional compact runtime state summary such as health, ammo, or team.</param>
/// <param name="Category">Optional coarse grouping token (e.g. player, enemy, ally, item, machine, light, prop).</param>
/// <param name="Relevance">Sorting priority where higher values surface first in relevance-ordered listings.</param>
/// <param name="IsPlayer">Whether this Ent is the active player reported by a spatial view adapter.</param>
/// <param name="Distance">Optional 3D distance from the active player or camera when spatial data is available.</param>
/// <param name="ArenaName">Human-readable name of the owning arena, if known.</param>
/// <param name="ArenaType">Full CLR name of the owning arena service, or null when discovered only through a bag.</param>
/// <param name="Summary">Human-readable <c>Ent.ToString()</c> summary.</param>
/// <param name="ComponentCount">Number of user-visible sparse and archetypal components present on this Ent.</param>
/// <param name="Components">Sorted display names of components present on this Ent.</param>
/// <param name="Bags">Short names of scoped <see cref="IEntIdxBag"/> services currently containing this Ent.</param>
public record BridgeEntSummary(
    string Id,
    string? Label,
    string? Kind,
    string? Subtitle,
    string? Category,
    int Relevance,
    bool IsPlayer,
    float? Distance,
    string? ArenaName,
    string? ArenaType,
    string Summary,
    int ComponentCount,
    string[] Components,
    string[] Bags);
