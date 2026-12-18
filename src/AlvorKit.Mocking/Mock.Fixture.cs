namespace AlvorKit;

public static partial class Mock
{
    /// <summary>
    /// Initializes all <see cref="MockAttribute"/>, <see cref="PartialMockAttribute"/>,
    /// <see cref="ProvideAttribute"/>, and <see cref="SutAttribute"/> members on <paramref name="target"/>,
    /// auto-creating strict mocks for any undeclared SUT constructor dependencies.
    /// </summary>
    public static MockFixture Init(object target) => Init(target, MockBehavior.Strict);

    /// <summary>
    /// Initializes all fixture-attributed members on <paramref name="target"/> using the specified
    /// fallback behavior for undeclared SUT constructor dependencies.
    /// </summary>
    public static MockFixture Init(object target, MockBehavior undeclaredBehavior) =>
        MockFixtureInitializer.Initialize(target, undeclaredBehavior);

    /// <summary>
    /// Initializes all fixture-attributed members on <paramref name="target"/> and ensures a constructed
    /// <typeparamref name="TSut"/> instance is available via <see cref="MockFixture.GetSut{T}"/>.
    /// </summary>
    public static MockFixture Init<TSut>(object target) where TSut : class =>
        Init<TSut>(target, MockBehavior.Strict);

    /// <summary>
    /// Initializes all fixture-attributed members on <paramref name="target"/> with the requested
    /// undeclared-dependency fallback behavior and ensures <typeparamref name="TSut"/> is constructed.
    /// </summary>
    public static MockFixture Init<TSut>(object target, MockBehavior undeclaredBehavior) where TSut : class
    {
        MockFixture fixture = MockFixtureInitializer.Initialize(target, undeclaredBehavior);
        _ = fixture.GetSut<TSut>();
        return fixture;
    }

    /// <summary>Creates an inline auto-mocker for <typeparamref name="TSut"/> with strict undeclared dependencies.</summary>
    public static MockAuto<TSut> Auto<TSut>() where TSut : class => Auto<TSut>(MockBehavior.Strict);

    /// <summary>Creates an inline auto-mocker for <typeparamref name="TSut"/> with the requested fallback behavior.</summary>
    public static MockAuto<TSut> Auto<TSut>(MockBehavior undeclaredBehavior) where TSut : class =>
        new(undeclaredBehavior);
}
