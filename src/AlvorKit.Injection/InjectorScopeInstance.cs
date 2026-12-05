namespace AlvorKit;

/// <summary>Describes one cached service instance currently owned by an injector scope.</summary>
/// <param name="Instance">Cached service instance.</param>
/// <param name="ImplementationType">Concrete CLR type of <paramref name="Instance"/>.</param>
/// <param name="Aliases">Registered service or interface aliases in the same scope pointing to <paramref name="Instance"/>.</param>
public record InjectorScopeInstance(
    object Instance,
    Type ImplementationType,
    Type[] Aliases);
