namespace AlvorKit;

/// <summary>Sample cyclic reference object used to verify bounded object inspection in AlvorBridge.</summary>
public class BridgeTestCyclicNode(string label)
{
    private readonly string label = label;
    private BridgeTestCyclicNode? next;

    public string Label => label;

    public BridgeTestCyclicNode? Next
    {
        get => next;
        set => next = value;
    }

    public int BrokenProperty => throw new InvalidOperationException("Boom");
}
