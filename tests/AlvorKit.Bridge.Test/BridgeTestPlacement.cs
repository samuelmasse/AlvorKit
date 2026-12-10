namespace AlvorKit;

/// <summary>Sample placement record with Kind and path-style Tag used to verify Bridge identity extraction.</summary>
public record BridgeTestPlacement(string Kind, string Tag, Vec3 Position, Quat Orientation);
