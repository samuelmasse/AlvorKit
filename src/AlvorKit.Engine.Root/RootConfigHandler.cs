namespace AlvorKit;

/// <summary>Resolves parsed configuration records into their declared injector scopes.</summary>
public class RootConfigHandler(ConfigLoadResult config) : InjectorCustomHandler
{
    /// <inheritdoc />
    public override bool Handles(Type type) => config.Contains(type);

    /// <inheritdoc />
    public override object Instantiate(Type type, InjectorScopeState state, InjectorPath path) =>
        config.Get(type);
}
