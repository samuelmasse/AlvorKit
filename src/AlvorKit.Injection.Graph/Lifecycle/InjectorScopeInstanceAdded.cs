namespace AlvorKit;

/// <summary>Notification raised when a tracked injector scope constructs or accepts a service instance.</summary>
/// <param name="ScopeId">Identifier of the scope that owns the instance.</param>
/// <param name="ScopeType">Full CLR name of the owning scope type.</param>
/// <param name="ScopeLabel">Optional diagnostic label of the owning scope.</param>
/// <param name="ImplementationType">Full CLR name of the concrete service instance type.</param>
public record InjectorScopeInstanceAdded(
    InjectorScopeId ScopeId,
    string ScopeType,
    string? ScopeLabel,
    string ImplementationType);
