namespace AlvorKit;

/// <summary>Abstraction over <see cref="MetadataUpdater"/> for deterministic testing of <see cref="BridgePatchLedger"/>.</summary>
internal interface IBridgePatchRuntime
{
    /// <summary>Gets whether runtime metadata updates are enabled in the current process.</summary>
    bool IsSupported { get; }

    /// <summary>Applies a validated EnC metadata, IL, and PDB delta to <paramref name="assembly"/>.</summary>
    void ApplyUpdate(Assembly assembly, ReadOnlySpan<byte> metadataDelta, ReadOnlySpan<byte> ilDelta, ReadOnlySpan<byte> pdbDelta);
}

/// <summary>Production runtime adapter forwarding metadata deltas to <see cref="MetadataUpdater"/>.</summary>
internal class CoreClrBridgePatchRuntime : IBridgePatchRuntime
{
    /// <inheritdoc/>
    public bool IsSupported => MetadataUpdater.IsSupported;

    /// <inheritdoc/>
    public void ApplyUpdate(Assembly assembly, ReadOnlySpan<byte> metadataDelta, ReadOnlySpan<byte> ilDelta, ReadOnlySpan<byte> pdbDelta) =>
        MetadataUpdater.ApplyUpdate(assembly, metadataDelta, ilDelta, pdbDelta);
}

/// <summary>Invokes <see cref="MetadataUpdateHandlerAttribute"/> cache-clear and update callbacks after a patch commits.</summary>
internal static class BridgeMetadataHandlers
{
    /// <summary>Runs <c>ClearCache</c> followed by <c>UpdateApplication</c> across loaded assemblies in dependency order.</summary>
    internal static string[] Notify(Type[] changedTypes)
    {
        var warnings = new List<string>();
        MetadataUpdateHandlerAttribute[] attributes;

        try
        {
            attributes =
            [
                .. DependencyOrder(AppDomain.CurrentDomain.GetAssemblies())
                    .SelectMany(static assembly => assembly.GetCustomAttributes<MetadataUpdateHandlerAttribute>())
            ];
        }
        catch (Exception exception)
        {
            return [$"Metadata-update handler discovery failed: {exception.Message}"];
        }

        var handlers = attributes
            .Select(static attribute => attribute.HandlerType)
            .Distinct()
            .ToArray();

        Invoke(handlers, "ClearCache", changedTypes, warnings);
        Invoke(handlers, "UpdateApplication", changedTypes, warnings);
        return [.. warnings];
    }

    private static void Invoke(Type[] handlers, string methodName, Type[] changedTypes, List<string> warnings)
    {
        for (var i = 0; i < handlers.Length; i++)
        {
            var handler = handlers[i];
            MethodInfo? method;

            try
            {
                method = handler.GetMethod(
                    methodName,
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static,
                    [typeof(Type[])]);
            }
            catch (Exception exception)
            {
                warnings.Add($"{handler.FullName}.{methodName} resolution failed: {exception.Message}");
                continue;
            }

            if (method == null)
                continue;

            try
            {
                method.Invoke(null, [changedTypes]);
            }
            catch (Exception exception)
            {
                var cause = exception is TargetInvocationException { InnerException: { } inner } ? inner : exception;
                warnings.Add($"{handler.FullName}.{methodName} failed: {cause.Message}");
            }
        }
    }

    private static Assembly[] DependencyOrder(Assembly[] assemblies)
    {
        var byName = new Dictionary<string, Assembly>(StringComparer.Ordinal);

        for (var i = 0; i < assemblies.Length; i++)
        {
            var assembly = assemblies[i];
            var name = assembly.IsDynamic ? null : assembly.GetName().Name;

            if (name != null)
                byName.TryAdd(name, assembly);
        }

        var ordered = new List<Assembly>(byName.Count);
        var visiting = new HashSet<string>(StringComparer.Ordinal);
        var visited = new HashSet<string>(StringComparer.Ordinal);

        foreach (var assembly in byName.Values.OrderBy(static a => a.FullName, StringComparer.Ordinal))
            Visit(assembly, byName, visiting, visited, ordered);

        return [.. ordered];
    }

    private static void Visit(
        Assembly assembly,
        Dictionary<string, Assembly> byName,
        HashSet<string> visiting,
        HashSet<string> visited,
        List<Assembly> ordered)
    {
        var name = assembly.GetName().Name!;

        if (!visited.Add(name) || !visiting.Add(name))
            return;

        foreach (var reference in assembly.GetReferencedAssemblies())
        {
            if (reference.Name is { } dependencyName && byName.TryGetValue(dependencyName, out var dependency))
                Visit(dependency, byName, visiting, visited, ordered);
        }

        visiting.Remove(name);
        ordered.Add(assembly);
    }
}
