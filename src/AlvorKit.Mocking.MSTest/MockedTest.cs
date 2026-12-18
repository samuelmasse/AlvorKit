using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace AlvorKit;

/// <summary>
/// MSTest base class that automatically initializes <see cref="MockAttribute"/>,
/// <see cref="PartialMockAttribute"/>, <see cref="ProvideAttribute"/>, and <see cref="SutAttribute"/>
/// members before every test method via <see cref="Mock.Init(object)"/>.
/// </summary>
public abstract class MockedTest
{
    private MockFixture? fixture;

    /// <summary>Gets the initialized mock fixture for the current test execution.</summary>
    protected MockFixture Fixture => fixture
        ?? throw new MockException("MockedTest fixture has not been initialized yet.");

    /// <summary>Gets the fallback behavior applied to undeclared SUT constructor dependencies.</summary>
    protected virtual MockBehavior UndeclaredDependencyBehavior => MockBehavior.Strict;

    /// <summary>Gets the mock or provided instance injected for <typeparamref name="TDependency"/>.</summary>
    protected TDependency Dep<TDependency>() where TDependency : class => Fixture.Get<TDependency>();

    /// <summary>Initializes declared mocks and systems under test before each test method.</summary>
    [TestInitialize]
    public void InitializeMocks() => fixture = CreateFixture();

    /// <summary>Creates the fixture instance for this test class.</summary>
    protected virtual MockFixture CreateFixture() => Mock.Init(this, UndeclaredDependencyBehavior);
}

/// <summary>
/// MSTest base class that automatically initializes declared mock/provided members and constructs
/// <typeparamref name="TSut"/> before every test method, exposing it through <see cref="Sut"/>.
/// </summary>
public abstract class MockedTest<TSut> : MockedTest
    where TSut : class
{
    /// <summary>Gets the auto-constructed system under test for the current test execution.</summary>
    protected TSut Sut => Fixture.GetSut<TSut>();

    /// <summary>Creates the fixture and constructs <typeparamref name="TSut"/>.</summary>
    protected override MockFixture CreateFixture() => Mock.Init<TSut>(this, UndeclaredDependencyBehavior);
}
