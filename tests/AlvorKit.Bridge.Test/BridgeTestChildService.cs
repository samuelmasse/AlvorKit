namespace AlvorKit;

/// <summary>Child-scoped service taking a cross-scope interface dependency and its own scope for dependency tests.</summary>
/// <param name="rootService">Parent-scoped service resolved via interface alias.</param>
/// <param name="scope">Owning child scope.</param>
[BridgeTestChild]
public class BridgeTestChildService(IBridgeTestService rootService, BridgeTestChildScope scope)
{
    /// <summary>Gets the parent-scoped service dependency.</summary>
    public IBridgeTestService RootService => rootService;

    /// <summary>Gets the owning child scope.</summary>
    public BridgeTestChildScope Scope => scope;
}
