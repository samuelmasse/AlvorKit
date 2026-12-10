namespace AlvorKit;

/// <summary>Executes live component writes, unsets, and Ent disposals for AlvorBridge HTTP mutation routes.</summary>
internal static class BridgeEntMutationEngine
{
    /// <summary>Result of attempting a live component write/unset or Ent disposal.</summary>
    internal readonly record struct MutationResult(int StatusCode, string? Error, BridgeEntDetail? Detail);

    /// <summary>Mutates or unsets <paramref name="componentName"/> on <paramref name="entId"/> in <paramref name="scopeId"/>.</summary>
    internal static MutationResult MutateComponent(
        InjectorScopeGraph graph,
        BridgeEntTable entTable,
        BridgeExtensions extensions,
        long scopeId,
        string entId,
        string componentName,
        bool unset,
        JsonElement value)
    {
        var targetNode = BridgeEntInspector.FindScopeNode(graph, scopeId);

        if (targetNode == null || !graph.TryGetActiveScope(targetNode.Id, out var scope))
            return new(404, $"Unknown or ended scope '{scopeId}'.", null);

        if (!entTable.TryResolve(scopeId, entId, out var record))
            return new(404, $"Unknown or disposed Ent '{entId}' in scope '{scopeId}'.", null);

        BridgeScopeEcsCatalog.Collect(scope, out var arenas, out _);
        var mutator = new BridgeComponentMutator(componentName, unset, value, extensions);
        var handled = false;

        for (var i = 0; i < arenas.Count; i++)
        {
            if (arenas[i].Arena is IEntMutableArena mutable && mutable.TryMutate(record.Ent, mutator))
            {
                handled = true;
                break;
            }
        }

        if (mutator.Error != null)
            return new(400, mutator.Error, null);

        if (!handled)
            return new(404, $"Component '{componentName}' not found or arena is read-only for '{entId}'.", null);

        extensions.NotifyEntMutated(scope, record.Ent, mutator.MatchedName ?? componentName);
        var detail = BridgeEntInspector.InspectEnt(graph, entTable, extensions, scopeId, entId);
        return new(200, null, detail);
    }

    /// <summary>Disposes <paramref name="entId"/> through its owning mutable arena when supported.</summary>
    internal static MutationResult DisposeEnt(
        InjectorScopeGraph graph,
        BridgeEntTable entTable,
        long scopeId,
        string entId)
    {
        var targetNode = BridgeEntInspector.FindScopeNode(graph, scopeId);

        if (targetNode == null || !graph.TryGetActiveScope(targetNode.Id, out var scope))
            return new(404, $"Unknown or ended scope '{scopeId}'.", null);

        if (!entTable.TryResolve(scopeId, entId, out var record))
            return new(404, $"Unknown or disposed Ent '{entId}' in scope '{scopeId}'.", null);

        BridgeScopeEcsCatalog.Collect(scope, out var arenas, out _);

        for (var i = 0; i < arenas.Count; i++)
        {
            if (arenas[i].Arena is IEntMutableArena mutable && mutable.TryDispose(record.Ent))
                return new(200, null, null);
        }

        return new(400, $"Ent '{entId}' cannot be disposed through its owning arena.", null);
    }

    private class BridgeComponentMutator(
        string targetName,
        bool unset,
        JsonElement json,
        BridgeExtensions extensions) : IEntMutator
    {
        private string? error;
        private string? matchedName;

        internal string? Error => error;
        internal string? MatchedName => matchedName;

        public bool Mutate<TEnt, T, N>(TEnt ent) where TEnt : IEntMut
        {
            var display = BridgeComponentMeta<N>.DisplayName;

            if (!MatchesName(display, typeof(N).Name))
                return false;

            matchedName = display;

            if (unset)
            {
                ent.Unset<T, N>();
                return true;
            }

            if (!extensions.TryParseValue(typeof(T), json, out var parsed, out error))
                return true;

            var typed = (T)parsed!;
            ent.Set<T, N>(in typed);
            return true;
        }

        public bool MutateArchetypal<TEnt, T, N, A>(TEnt ent) where TEnt : IEntMut
        {
            var display = BridgeComponentMeta<N, A>.DisplayName;

            if (!MatchesName(display, typeof(N).Name))
                return false;

            matchedName = display;

            if (unset)
            {
                ent.UnsetArchetypal<T, N, A>();
                return true;
            }

            if (!extensions.TryParseValue(typeof(T), json, out var parsed, out error))
                return true;

            var typed = (T)parsed!;
            ent.SetArchetypal<T, N, A>(in typed);
            return true;
        }

        private bool MatchesName(string displayName, string markerName)
        {
            if (displayName.Equals(targetName, StringComparison.OrdinalIgnoreCase))
                return true;

            var dot = displayName.IndexOf('.');
            return dot >= 0 && displayName.AsSpan(dot + 1).Equals(targetName, StringComparison.OrdinalIgnoreCase)
                || markerName.Equals(targetName, StringComparison.OrdinalIgnoreCase);
        }
    }
}
