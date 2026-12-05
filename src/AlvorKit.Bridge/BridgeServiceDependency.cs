namespace AlvorKit;

/// <summary>Describes one constructor dependency of a cached service instance.</summary>
/// <param name="ParameterName">Constructor parameter name.</param>
/// <param name="ParameterType">Requested parameter CLR type name.</param>
/// <param name="ResolvedType">Concrete CLR type currently supplying this dependency in the scope chain, if cached.</param>
/// <param name="OwnerScopeId">Identifier of the active scope supplying this dependency, if cached.</param>
public record BridgeServiceDependency(
    string ParameterName,
    string ParameterType,
    string? ResolvedType,
    long? OwnerScopeId);
