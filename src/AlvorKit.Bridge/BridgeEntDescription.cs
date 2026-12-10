namespace AlvorKit;

/// <summary>Game-authored diagnostic metadata enriching one live Ent in AlvorBridge.</summary>
/// <param name="Label">Primary human-readable name (for example, "Master Chief" or "Grunt Minor").</param>
/// <param name="Kind">Concise domain role or object kind (for example, "Player", "Actor", "Weapon", "Scenery").</param>
/// <param name="Subtitle">Optional live status line (for example, "Covenant · HP 30/30 · lz_search").</param>
/// <param name="Category">Semantic visual bucket (for example, "player", "ally", "enemy", "item", "machine", "light", "prop").</param>
/// <param name="Relevance">Sorting priority where higher values appear first in Ent lists and spatial overlays.</param>
public readonly record struct BridgeEntDescription(
    string? Label,
    string? Kind,
    string? Subtitle,
    string? Category,
    int Relevance);
