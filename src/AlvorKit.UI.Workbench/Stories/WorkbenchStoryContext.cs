namespace AlvorKit;

/// <summary>Provides mount-time access to the UI slot, root scope, isolated story scope, scope builder, and shared fixtures.</summary>
/// <param name="slot">Dedicated UI mount node cleared between story switches and reloads.</param>
/// <param name="root">Pinned engine root scope hosting shared graphics, input, and UI runtimes.</param>
/// <param name="scopeBuilder">Isolated per-story scope builder with auto-mocking support.</param>
/// <param name="fixtures">Shared fixture registry populated by the workbench host.</param>
public class WorkbenchStoryContext(
    EntMut slot,
    RootScope? root,
    WorkbenchScopeBuilder scopeBuilder,
    WorkbenchFixtures fixtures)
{
    /// <summary>Gets the mount slot node under which the story builds its UI subtree.</summary>
    public EntMut Slot => slot;

    /// <summary>Gets the pinned engine root scope, or <see langword="null"/> in lightweight headless tests.</summary>
    public RootScope? Root => root;

    /// <summary>Gets the isolated child injector scope created exclusively for this story mount.</summary>
    public InjectorScope StoryScope => scopeBuilder.Scope;

    /// <summary>Gets the per-story dependency and auto-mock builder.</summary>
    public WorkbenchScopeBuilder Services => scopeBuilder;

    /// <summary>Gets the shared fixture container supplied by the workbench host.</summary>
    public WorkbenchFixtures Fixtures => fixtures;

    /// <summary>Retrieves a registered fixture of type <typeparamref name="T"/>.</summary>
    public T GetFixture<T>() where T : notnull => fixtures.Get<T>();

    /// <summary>Attempts to retrieve a registered fixture of type <typeparamref name="T"/>.</summary>
    public bool TryGetFixture<T>([NotNullWhen(true)] out T? value) where T : notnull => fixtures.TryGet(out value);
}
