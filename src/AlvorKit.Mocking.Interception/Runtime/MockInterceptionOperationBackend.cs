namespace AlvorKit;

/// <summary>
/// Binds Mocking operations and automatic concrete-method interception to the Interception-backed runtime.
/// </summary>
internal class MockInterceptionOperationBackend : IMockOperationBackend
{
    private static readonly MockInterceptionOperationBackend Singleton = new();

    private readonly MockConcreteCoordinator coordinator = new();

    private MockInterceptionOperationBackend()
    {
    }

    /// <summary>Gets the single operation backend instance.</summary>
    internal static MockInterceptionOperationBackend Instance => Singleton;

    /// <summary>Gets the process-wide automatic concrete-method interception coordinator.</summary>
    internal MockConcreteCoordinator Coordinator => coordinator;

    /// <inheritdoc />
    public string Name => "interception";

    /// <inheritdoc />
    public void PrepareMockType(Type type, bool includeVirtuals) =>
        coordinator.PrepareMockType(type, includeVirtuals);

    /// <inheritdoc />
    public void PrepareCapture(Delegate capture) =>
        coordinator.PrepareCapture(capture);

    /// <inheritdoc />
    public string? DiagnoseMissedCapture(Delegate capture) =>
        coordinator.DiagnoseMissedCapture(capture);

    /// <inheritdoc />
    public TDelegate BindInterception<TDelegate>(
        MockInterceptionSiteDescriptor site,
        MemberInfo operation,
        TDelegate original)
        where TDelegate : Delegate =>
        MockInterceptionRuntime.Bind(site, operation, original);
}
