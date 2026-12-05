namespace AlvorKit;

/// <summary>Read-only cached instance inspection helpers for <see cref="InjectorScopeState"/>.</summary>
public partial record InjectorScopeState
{
    /// <summary>
    /// Captures all non-scope instances currently cached in this scope without constructing any lazy bindings.
    /// </summary>
    public InjectorScopeInstance[] SnapshotInstances()
    {
        Dictionary<object, List<Type>> grouped = [with(ReferenceEqualityComparer.Instance)];

        foreach (var entry in instances)
        {
            if (ReferenceEquals(entry.Value, Owner))
                continue;

            if (!grouped.TryGetValue(entry.Value, out var keys))
            {
                keys = [];
                grouped[entry.Value] = keys;
            }

            keys.Add(entry.Key);
        }

        var result = new InjectorScopeInstance[grouped.Count];
        var index = 0;

        foreach (var entry in grouped)
        {
            var implementationType = entry.Key.GetType();
            var aliases = entry.Value
                .Where(type => type != implementationType)
                .OrderBy(static type => type.FullName ?? type.Name, StringComparer.Ordinal)
                .ToArray();
            result[index++] = new(entry.Key, implementationType, aliases);
        }

        result.AsSpan().Sort(static (left, right) =>
            StringComparer.Ordinal.Compare(
                left.ImplementationType.FullName ?? left.ImplementationType.Name,
                right.ImplementationType.FullName ?? right.ImplementationType.Name));
        return result;
    }
}
