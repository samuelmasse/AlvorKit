namespace AlvorKit;

/// <summary>Parsed query parameters for <c>GET /api/scopes/{id}/ents</c> and <c>/spatial</c>.</summary>
/// <param name="Arena">Optional arena type filter (short or full name).</param>
/// <param name="Bag">Optional bag type filter (short or full name).</param>
/// <param name="Category">Optional pre-parsed category filter tokens (e.g. player, enemy, item, prop).</param>
/// <param name="ExcludeCategory">Optional pre-parsed category exclusion tokens (e.g. prop).</param>
/// <param name="HasComponents">Optional component names that every returned Ent must possess.</param>
/// <param name="Search">Optional free-text filter matching Ent ID, label, subtitle, kind, summary, or components.</param>
/// <param name="Sort">Optional sort mode: <c>relevance</c> (default), <c>distance</c>, or <c>id</c>.</param>
/// <param name="Offset">Zero-based pagination offset.</param>
/// <param name="Limit">Maximum number of Ents returned in the page.</param>
internal record BridgeEntQuery(
    string? Arena,
    string? Bag,
    string[] Category,
    string[] ExcludeCategory,
    string[] HasComponents,
    string? Search,
    string? Sort,
    int Offset,
    int Limit);
