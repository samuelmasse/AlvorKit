namespace AlvorKit;

/// <summary>Boolean ECS marker component used for bag classification tests in AlvorKit.Bridge.Test.</summary>
public class BridgeTestMarker : IComponent
{
    /// <inheritdoc />
    public static EntComponent Component => new(typeof(bool), typeof(BridgeTestMarker), false);
}
