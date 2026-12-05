namespace AlvorKit;

/// <summary>Boolean ECS gate component used for gated-bag classification tests in AlvorKit.Bridge.Test.</summary>
public class BridgeTestGate : IComponent
{
    /// <inheritdoc />
    public static EntComponent Component => new(typeof(bool), typeof(BridgeTestGate), false);
}
