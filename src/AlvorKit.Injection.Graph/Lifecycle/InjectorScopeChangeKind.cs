namespace AlvorKit;

/// <summary>Describes which lifecycle or metadata change occurred on a tracked injector scope.</summary>
public enum InjectorScopeChangeKind
{
    /// <summary>A new active scope was added to the graph.</summary>
    Created,

    /// <summary>An active scope's diagnostic label was set or cleared.</summary>
    Labeled,

    /// <summary>An active scope entered teardown and stopped accepting new work.</summary>
    Ending,

    /// <summary>A scope finished teardown and its instance was released by the graph.</summary>
    Ended
}
