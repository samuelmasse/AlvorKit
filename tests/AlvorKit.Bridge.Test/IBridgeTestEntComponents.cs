namespace AlvorKit;

/// <summary>Generated sparse and archetypal test components for AlvorBridge ECS explorer tests.</summary>
[Components]
public interface IBridgeTestEntComponents
{
    [ComponentToString] string? Name { get; set; }
    bool IsActor { get; set; }
    bool IsActive { get; set; }
    float Health { get; set; }
    double Precision { get; set; }
    long Tick { get; set; }
    byte Tier { get; set; }
    decimal Score { get; set; }
    Guid Id { get; set; }
    BridgeTestFaction Faction { get; set; }
    EntMutIdx Target { get; set; }
    EntMutIdx[]? Targets { get; set; }
    BridgeTestCyclicNode? Node { get; set; }
    List<int>? Numbers { get; set; }
    Vec3 Position { get; set; }
    Vec3d WorldPosition { get; set; }
    Box3d HitBox { get; set; }
    Quat Orientation { get; set; }
    BridgeTestPlacement? Placement { get; set; }

    [Archetypal]
    int Speed { get; set; }
}
