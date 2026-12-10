namespace AlvorKit;

/// <summary>Wire-safe metadata for one tracked injector scope in AlvorBridge.</summary>
/// <param name="Id">Stable graph node identifier.</param>
/// <param name="ParentId">Parent scope identifier, or null for the root scope.</param>
/// <param name="ScopeType">Full CLR name of the scope type.</param>
/// <param name="AttributeType">Full CLR name of the scope attribute type, if any.</param>
/// <param name="Label">Optional diagnostic label attached to the scope.</param>
/// <param name="Lifecycle">Lifecycle state name (Active, Ending, or Ended).</param>
/// <param name="CreatedRevision">Graph revision when this scope was created.</param>
/// <param name="ChangedRevision">Most recent graph revision that changed this scope.</param>
/// <param name="ServiceCount">Number of cached service instances currently owned by this scope.</param>
/// <param name="EntCount">Total live Ent allocations across <see cref="IEntArena"/> services owned by this scope.</param>
public record BridgeScopeNode(
    long Id,
    long? ParentId,
    string ScopeType,
    string? AttributeType,
    string? Label,
    string Lifecycle,
    long CreatedRevision,
    long ChangedRevision,
    int ServiceCount,
    int EntCount)
{
    /// <summary>Projects one immutable injector scope snapshot into a wire-safe node.</summary>
    internal static BridgeScopeNode From(InjectorScopeGraphNodeSnapshot snapshot, int serviceCount, int entCount) =>
        new(
            snapshot.Id.Value,
            snapshot.ParentId?.Value,
            snapshot.ScopeType,
            snapshot.AttributeType,
            snapshot.Label,
            snapshot.Lifecycle.ToString(),
            snapshot.CreatedRevision,
            snapshot.ChangedRevision,
            serviceCount,
            entCount);
}
