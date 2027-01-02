namespace AlvorKit;

/// <summary>Typed container of shared read-only fixture data injected into mounted menu stories.</summary>
public class WorkbenchFixtures
{
    private readonly Dictionary<Type, object> values = [];

    /// <summary>Stores or replaces a fixture value keyed by <typeparamref name="T"/>.</summary>
    public WorkbenchFixtures Set<T>(T value) where T : notnull
    {
        values[typeof(T)] = value;
        return this;
    }

    /// <summary>Gets the registered fixture of type <typeparamref name="T"/>, throwing if absent.</summary>
    public T Get<T>() where T : notnull
    {
        if (values.TryGetValue(typeof(T), out var found))
            return (T)found;

        throw new KeyNotFoundException($"No workbench fixture of type '{typeof(T).FullName}' was registered.");
    }

    /// <summary>Attempts to retrieve a registered fixture of type <typeparamref name="T"/>.</summary>
    public bool TryGet<T>([NotNullWhen(true)] out T? value) where T : notnull
    {
        if (values.TryGetValue(typeof(T), out var found))
        {
            value = (T)found;
            return true;
        }

        value = default;
        return false;
    }

    /// <summary>Removes all registered fixtures.</summary>
    public void Clear() => values.Clear();
}
