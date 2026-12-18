namespace AlvorKit;

/// <summary>
/// Marks a test-class field or writable property to be populated automatically with a mock
/// by <see cref="Mock.Init(object)"/> and injected into <see cref="SutAttribute"/> targets.
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public class MockAttribute : Attribute
{
    private readonly MockBehavior behavior;

    /// <summary>Creates a strict mock attribute.</summary>
    public MockAttribute() => behavior = MockBehavior.Strict;

    /// <summary>Creates a mock attribute with the requested fallback behavior.</summary>
    public MockAttribute(MockBehavior behavior) => this.behavior = behavior;

    /// <summary>Gets the fallback behavior used when creating the mock.</summary>
    public MockBehavior Behavior => behavior;
}

/// <summary>
/// Marks a pre-initialized test-class field or property to be wrapped with <see cref="Mock.Partial{T}(T)"/>
/// by <see cref="Mock.Init(object)"/> and injected into <see cref="SutAttribute"/> targets.
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public class PartialMockAttribute : Attribute
{
}

/// <summary>
/// Marks a pre-initialized real or value field/property on a test class to be injected into
/// <see cref="SutAttribute"/> constructors by <see cref="Mock.Init(object)"/>.
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public class ProvideAttribute : Attribute
{
}

/// <summary>
/// Marks a test-class field or writable property as a system under test to be constructed
/// automatically by <see cref="Mock.Init(object)"/> using declared mocks, provided values,
/// and auto-mocked remaining constructor dependencies.
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public class SutAttribute : Attribute
{
    private readonly MockBehavior? undeclaredBehavior;

    /// <summary>Creates a SUT attribute using the fixture's default fallback behavior for undeclared dependencies.</summary>
    public SutAttribute() => undeclaredBehavior = null;

    /// <summary>Creates a SUT attribute with an explicit fallback behavior for undeclared dependencies.</summary>
    public SutAttribute(MockBehavior undeclaredBehavior) => this.undeclaredBehavior = undeclaredBehavior;

    /// <summary>Gets the optional fallback behavior override for undeclared constructor dependencies.</summary>
    public MockBehavior? UndeclaredBehavior => undeclaredBehavior;
}
