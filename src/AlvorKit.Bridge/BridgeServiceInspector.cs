namespace AlvorKit;

/// <summary>Inspects cached service instances, runtime roles, aliases, and dependency owners for tracked scopes.</summary>
internal static class BridgeServiceInspector
{
    /// <summary>Returns cached service and live Ent counts for an active scope, or zeros if ended.</summary>
    internal static (int ServiceCount, int EntCount) CountScope(InjectorScopeGraph graph, InjectorScopeId scopeId)
    {
        if (!graph.TryGetActiveScope(scopeId, out var scope))
            return (0, 0);

        var instances = scope.SnapshotInstances();
        var ents = 0;
        var seen = new HashSet<IEntArena>(ReferenceEqualityComparer.Instance);
        List<EntArenaEntry> sourceBuffer = [];

        foreach (var entry in instances)
        {
            if (entry.Instance is IEntArena arena && arena.IsAlive && seen.Add(arena))
            {
                ents += arena.Allocated;
            }
            else if (entry.Instance is IEntArenaSource source)
            {
                sourceBuffer.Clear();
                source.CopyArenas(sourceBuffer);

                foreach (var child in sourceBuffer)
                {
                    if (child.Arena.IsAlive && seen.Add(child.Arena))
                        ents += child.Arena.Allocated;
                }
            }
        }

        return (instances.Length, ents);
    }

    /// <summary>Builds a read-only service snapshot for <paramref name="scopeId"/>, or null when the scope does not exist.</summary>
    internal static BridgeScopeServices? InspectScope(InjectorScopeGraph graph, long scopeId)
    {
        var snapshot = graph.Snapshot(true);
        var node = FindScopeNode(snapshot.Nodes, scopeId);

        if (node == null)
            return null;

        if (!graph.TryGetActiveScope(node.Id, out var activeScope))
            return new(scopeId, node.ScopeType, node.Label, node.Lifecycle.ToString(), 0, []);

        Dictionary<long, InjectorScopeGraphNodeSnapshot> byId = [];

        foreach (var item in snapshot.Nodes)
            byId[item.Id.Value] = item;

        var resolvedByType = BuildChainLookup(graph, byId, node);
        var instances = activeScope.SnapshotInstances();
        var services = new BridgeServiceInfo[instances.Length];

        for (var i = 0; i < instances.Length; i++)
            services[i] = DescribeService(instances[i], resolvedByType);

        return new(scopeId, node.ScopeType, node.Label, node.Lifecycle.ToString(), services.Length, services);
    }

    private static InjectorScopeGraphNodeSnapshot? FindScopeNode(InjectorScopeGraphNodeSnapshot[] nodes, long scopeId)
    {
        foreach (var candidate in nodes)
        {
            if (candidate.Id.Value == scopeId)
                return candidate;
        }

        return null;
    }

    private static Dictionary<Type, (long ScopeId, Type ImplType)> BuildChainLookup(
        InjectorScopeGraph graph,
        Dictionary<long, InjectorScopeGraphNodeSnapshot> byId,
        InjectorScopeGraphNodeSnapshot targetNode)
    {
        List<InjectorScopeGraphNodeSnapshot> chain = [];
        var current = targetNode;

        while (current != null)
        {
            chain.Add(current);
            current = current.ParentId is { } parent && byId.TryGetValue(parent.Value, out var parentNode) ? parentNode : null;
        }

        chain.Reverse();

        Dictionary<Type, (long ScopeId, Type ImplType)> resolved = [];

        foreach (var node in chain)
        {
            if (!graph.TryGetActiveScope(node.Id, out var scope))
                continue;

            var scopeType = scope.GetType();
            resolved[scopeType] = (node.Id.Value, scopeType);

            foreach (var entry in scope.SnapshotInstances())
            {
                resolved[entry.ImplementationType] = (node.Id.Value, entry.ImplementationType);

                foreach (var alias in entry.Aliases)
                    resolved[alias] = (node.Id.Value, entry.ImplementationType);
            }
        }

        return resolved;
    }

    private static BridgeServiceInfo DescribeService(
        InjectorScopeInstance entry,
        Dictionary<Type, (long ScopeId, Type ImplType)> resolvedByType)
    {
        var (role, summary) = Classify(entry.Instance, entry.ImplementationType);
        var aliases = new string[entry.Aliases.Length];

        for (var i = 0; i < entry.Aliases.Length; i++)
            aliases[i] = FormatTypeName(entry.Aliases[i]);

        var dependencies = InspectDependencies(entry.ImplementationType, resolvedByType);
        return new(FormatTypeName(entry.ImplementationType), role, summary, aliases, dependencies);
    }

    private static BridgeServiceDependency[] InspectDependencies(
        Type implementationType,
        Dictionary<Type, (long ScopeId, Type ImplType)> resolvedByType)
    {
        ConstructorInfo? best = null;
        var bestLength = -1;

        foreach (var ctor in implementationType.GetConstructors(BindingFlags.Public | BindingFlags.Instance))
        {
            var count = ctor.GetParameters().Length;

            if (count > bestLength)
            {
                best = ctor;
                bestLength = count;
            }
        }

        if (best == null || bestLength == 0)
            return [];

        var parameters = best.GetParameters();
        var result = new BridgeServiceDependency[parameters.Length];

        for (var i = 0; i < parameters.Length; i++)
        {
            var parameter = parameters[i];
            var found = resolvedByType.TryGetValue(parameter.ParameterType, out var owner);
            result[i] = new(
                parameter.Name ?? "",
                FormatTypeName(parameter.ParameterType),
                found ? FormatTypeName(owner.ImplType) : null,
                found ? owner.ScopeId : null);
        }

        return result;
    }

    private static (string Role, string? Summary) Classify(object instance, Type type)
    {
        if (instance is IEntArena arena)
            return ("ECS Arena", arena.IsAlive ? $"{arena.Allocated} Ents" : "Disposed");

        if (instance is IEntArenaSource source)
            return ("ECS Arena", FormatArenaSourceSummary(source));

        if (instance is EntIdxContext context)
            return ("ECS Context", context.IsAlive ? "Active" : "Disposed");

        if (instance is IEntIdxBag bag)
            return ("ECS Bag", FormatBagSummary(bag.Count, type));

        for (var current = type; current != null; current = current.BaseType)
        {
            var fullName = current.IsGenericType
                ? current.GetGenericTypeDefinition().FullName
                : current.FullName;

            if (fullName == "AlvorKit.GlLayer")
                return ("GPU", "GlLayer");

            if (fullName == "AlvorKit.AudioMixer")
                return ("Audio", $"{ReadIntProperty(instance, "SampleRate")} Hz");

            if (fullName == "AlvorKit.RootState")
                return ("State", ReadCurrentStateName(instance));

            if (fullName == "AlvorKit.RootScripts")
                return ("State", "RootScripts");
        }

        return ("Service", null);
    }

    private static int ReadIntProperty(object instance, string name) =>
        instance.GetType().GetProperty(name)?.GetValue(instance) is int value ? value : 0;

    private static string? ReadCurrentStateName(object instance) =>
        instance.GetType().GetProperty("Current")?.GetValue(instance)?.GetType().Name;

    private static string FormatArenaSourceSummary(IEntArenaSource source)
    {
        List<EntArenaEntry> entries = [];
        source.CopyArenas(entries);
        var total = 0;

        foreach (var entry in entries)
        {
            if (entry.Arena.IsAlive)
                total += entry.Arena.Allocated;
        }

        return entries.Count == 1 ? $"{total} Ents" : $"{total} Ents ({entries.Count} arenas)";
    }

    private static string FormatBagSummary(int count, Type type)
    {
        for (var current = type; current != null; current = current.BaseType)
        {
            if (!current.IsGenericType)
                continue;

            var def = current.GetGenericTypeDefinition();
            var args = current.GetGenericArguments();

            if (def == typeof(EntIdxBag<>))
                return $"{count} Ents ({BridgeComponentMeta.ShortTypeName(args[0])})";

            if (def == typeof(EntIdxGatedBag<,>))
                return $"{count} Ents ({BridgeComponentMeta.ShortTypeName(args[0])} & {BridgeComponentMeta.ShortTypeName(args[1])})";
        }

        return $"{count} Ents";
    }

    private static string FormatTypeName(Type type) => type.FullName ?? type.Name;
}
