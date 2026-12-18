namespace AlvorKit;

/// <summary>
/// Inline auto-mocker that lazily constructs <typeparamref name="TSut"/> with mocked or provided
/// constructor dependencies for tests that do not inherit a fixture base class.
/// </summary>
public class MockAuto<TSut> where TSut : class
{
    private readonly MockFixture fixture;
    private readonly MockBehavior undeclaredBehavior;
    private TSut? sut;

    /// <summary>Creates an inline auto-mocker for <typeparamref name="TSut"/>.</summary>
    internal MockAuto(MockBehavior undeclaredBehavior)
    {
        this.undeclaredBehavior = undeclaredBehavior;
        fixture = new(undeclaredBehavior);
    }

    /// <summary>Gets the constructed system under test, creating it on first access.</summary>
    public TSut Sut => sut ??= fixture.Create<TSut>(undeclaredBehavior);

    /// <summary>Registers a real instance or custom mock to be injected into <see cref="Sut"/>.</summary>
    public MockAuto<TSut> Use<TDependency>(TDependency instance)
    {
        if (sut != null)
            throw new MockException($"Cannot call Use<{typeof(TDependency).Name}> after Sut has already been constructed.");

        fixture.RegisterDeclared(typeof(TDependency), typeof(TDependency).Name, instance);
        return this;
    }

    /// <summary>Gets the mock or provided instance injected into <see cref="Sut"/> for <typeparamref name="TDependency"/>.</summary>
    public TDependency Dep<TDependency>() where TDependency : class => fixture.Get<TDependency>();
}
