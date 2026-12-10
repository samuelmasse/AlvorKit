namespace AlvorKit;

/// <summary>Wire-safe directional relationship between two spatial Ents (such as CombatTarget or HeldObject).</summary>
/// <param name="Name">Short component name describing the relationship.</param>
/// <param name="TargetId">Bridge identifier of the referenced live target Ent.</param>
public record BridgeSpatialLink(string Name, string TargetId);
