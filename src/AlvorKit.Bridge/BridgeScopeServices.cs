namespace AlvorKit;

/// <summary>Snapshot of all cached service instances currently owned by one tracked injector scope.</summary>
/// <param name="ScopeId">Identifier of the inspected scope.</param>
/// <param name="ScopeType">Full CLR name of the scope type.</param>
/// <param name="ScopeLabel">Optional diagnostic label attached to the scope.</param>
/// <param name="Lifecycle">Lifecycle state of the scope (Active, Ending, or Ended).</param>
/// <param name="Count">Number of cached service instances owned by the scope.</param>
/// <param name="Services">Ordered service summaries owned by the scope.</param>
public record BridgeScopeServices(
    long ScopeId,
    string ScopeType,
    string? ScopeLabel,
    string Lifecycle,
    int Count,
    BridgeServiceInfo[] Services);
