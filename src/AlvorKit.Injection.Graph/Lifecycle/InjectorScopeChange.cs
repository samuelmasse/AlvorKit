namespace AlvorKit;

/// <summary>Immutable notification raised whenever a tracked injector scope is created, relabeled, or ended.</summary>
/// <param name="Revision">Graph revision assigned to this transition.</param>
/// <param name="Kind">Transition kind that occurred on the scope.</param>
/// <param name="Node">Immutable node metadata captured at <paramref name="Revision"/>.</param>
public record InjectorScopeChange(
    long Revision,
    InjectorScopeChangeKind Kind,
    InjectorScopeGraphNodeSnapshot Node);
