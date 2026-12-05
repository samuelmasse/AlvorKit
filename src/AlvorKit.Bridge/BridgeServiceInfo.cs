namespace AlvorKit;

/// <summary>Read-only diagnostic summary of one cached service instance owned by a tracked scope.</summary>
/// <param name="ImplementationType">Concrete CLR type name of the cached service instance.</param>
/// <param name="Role">Auto-classified runtime role such as Service, ECS Arena, ECS Bag, GPU, Audio, or State.</param>
/// <param name="Summary">Optional lightweight runtime summary such as Ent count or active state name.</param>
/// <param name="Aliases">Registered interface or base-type aliases pointing to this instance in the owning scope.</param>
/// <param name="Dependencies">Constructor dependencies mapped to their supplying scope in the active chain.</param>
public record BridgeServiceInfo(
    string ImplementationType,
    string Role,
    string? Summary,
    string[] Aliases,
    BridgeServiceDependency[] Dependencies);
