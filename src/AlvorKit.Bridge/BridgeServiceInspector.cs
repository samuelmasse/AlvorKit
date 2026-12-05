namespace AlvorKit;

/// <summary>Inspects cached service instances, runtime roles, aliases, and dependency owners for tracked scopes.</summary>
internal static class BridgeServiceInspector
{
    /// <summary>Returns the cached service count for an active scope, or zero if the scope has ended.</summary>
    internal static int CountServices(InjectorScopeGraph graph, InjectorScopeId scopeId) =>
        graph.TryGetActiveScope(scopeId, out var scope) ? scope.SnapshotInstances().Length : 0;

    /// <summary>Builds a read-only service snapshot for <paramref name="scopeId"/>, or null when the scope does not exist.</summary>
    internal static BridgeScopeServices? InspectScope(InjectorScopeGraph graph, long scopeId)
    {
        var snapshot = graph.Snapshot(true);
        InjectorScopeGraphNodeSnapshot? targetNode = null;

        foreach (var candidate in snapshot.Nodes)
        {
            if (candidate.Id.Value == scopeId)
            {
                targetNode = candidate;
                break;
            }
        }

        if (targetNode == null)
            return null;

        if (!graph.TryGetActiveScope(targetNode.Id, out var activeScope))
        {
            return new(
                scopeId,
                targetNode.ScopeType,
                targetNode.Label,
                targetNode.Lifecycle.ToString(),
                0,
                []);
        }

        Dictionary<long, InjectorScopeGraphNodeSnapshot> byId = [];

        foreach (var node in snapshot.Nodes)
            byId[node.Id.Value] = node;

        var resolvedByType = BuildChainLookup(graph, byId, targetNode);
        var instances = activeScope.SnapshotInstances();
        var services = new BridgeServiceInfo[instances.Length];

        for (var i = 0; i < instances.Length; i++)
            services[i] = DescribeService(instances[i], resolvedByType);

        return new(
            scopeId,
            targetNode.ScopeType,
            targetNode.Label,
            targetNode.Lifecycle.ToString(),
            services.Length,
            services);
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
        for (var current = type; current != null; current = current.BaseType)
        {
            var fullName = current.IsGenericType
                ? current.GetGenericTypeDefinition().FullName
                : current.FullName;

            if (fullName == "AlvorKit.EntIdxArena")
                return ("ECS Arena", $"{ReadIntProperty(instance, "Allocated")} Ents");

            if (fullName == "AlvorKit.EntIdxContext")
                return ("ECS Context", ReadBoolProperty(instance, "IsAlive") ? "Active" : "Disposed");

            if (fullName == "AlvorKit.EntIdxBag`1")
            {
                var marker = ShortName(current.GetGenericArguments()[0]);
                return ("ECS Bag", $"{ReadIntProperty(instance, "Count")} Ents ({marker})");
            }

            if (fullName == "AlvorKit.EntIdxGatedBag`2")
            {
                var args = current.GetGenericArguments();
                return ("ECS Bag", $"{ReadIntProperty(instance, "Count")} Ents ({ShortName(args[0])} & {ShortName(args[1])})");
            }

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

    private static bool ReadBoolProperty(object instance, string name) =>
        instance.GetType().GetProperty(name)?.GetValue(instance) is true;

    private static string? ReadCurrentStateName(object instance) =>
        instance.GetType().GetProperty("Current")?.GetValue(instance)?.GetType().Name;

    private static string FormatTypeName(Type type) => type.FullName ?? type.Name;

    private static string ShortName(Type type)
    {
        var name = type.Name;
        var tick = name.IndexOf('`');
        return tick >= 0 ? name[..tick] : name;
    }
}
