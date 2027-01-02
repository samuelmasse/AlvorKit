namespace AlvorKit;

/// <summary>Custom injector handler routing story scope requests through <see cref="WorkbenchScopeBuilder"/>.</summary>
/// <param name="builder">Owning per-story scope builder.</param>
internal class WorkbenchScopeAutoHandler(WorkbenchScopeBuilder builder) : InjectorCustomHandler
{
    /// <inheritdoc />
    public override bool Handles(Type type) => type != typeof(WorkbenchStoryScope);

    /// <inheritdoc />
    public override object Instantiate(Type type, InjectorScopeState scope, InjectorPath path)
    {
        if (builder.TryResolveForHandler(type, out var instance))
            return instance;

        throw new InjectorException(path, $"WorkbenchScopeBuilder could not resolve '{type.FullName}'.");
    }
}
