namespace AlvorKit;

/// <summary>Zero-allocation coarse classification used to filter and rank Ents before formatting page rows.</summary>
/// <param name="Category">Semantic visual bucket (for example, "player", "ally", "enemy", "item", "machine", "light", "prop").</param>
/// <param name="Relevance">Sorting priority where higher values appear first in Ent lists and spatial overlays.</param>
public readonly record struct BridgeEntClassification(string Category, int Relevance);
