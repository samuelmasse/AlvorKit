namespace AlvorKit;

/// <summary>Materializes full display metadata, IDs, bags, and component lists only for the selected Ent page.</summary>
internal static class BridgeEntPageMaterializer
{
    /// <summary>Builds full <see cref="BridgeEntSummary"/> wire rows for the selected <paramref name="pageCandidates"/>.</summary>
    internal static BridgeEntSummary[] Materialize(
        InjectorScope scope,
        long scopeId,
        BridgeEntCandidate[] pageCandidates,
        List<(string Name, Type Type, string FullName, IEntArena Arena)> arenas,
        List<(Type Type, string ShortName, IEntIdxBag Bag)> bags,
        BridgeEntTable entTable,
        BridgeExtensions extensions,
        BridgeEntSortMode sortMode,
        int offset,
        int totalMatched,
        ref string? playerEntId)
    {
        if (pageCandidates.Length == 0)
            return [];

        BridgeScopeEcsCatalog.ResolvePageArenaIndices(arenas, pageCandidates);

        var page = new BridgeEntSummary[pageCandidates.Length];
        var visitor = new BridgeEntSummaryVisitor();

        for (var i = 0; i < pageCandidates.Length; i++)
        {
            var candidate = pageCandidates[i];
            var ent = candidate.Ent;
            var hasDesc = extensions.TryDescribe(scope, ent, out var desc);

            visitor.ResetForEnt(!hasDesc, false);
            ent.Visit(visitor);

            var names = visitor.CurrentComponents.ToArray();
            names.AsSpan().Sort(StringComparer.Ordinal);

            var memberBags = BridgeScopeEcsCatalog.FindBagsForEnt(bags, ent);
            var label = desc.Label ?? visitor.Label;
            var kind = desc.Kind ?? visitor.Kind ?? BridgeEntIdentity.InferKindFromBags(memberBags);
            var category = desc.Category ?? BridgeEntIdentity.InferCategory(kind, memberBags, candidate.IsPlayer);
            var relevance = BridgeEntInspector.ResolveRelevance(hasDesc, desc.Relevance, category, candidate.IsPlayer);

            string? arenaName = null;
            string? arenaType = null;

            if (candidate.ArenaIndex >= 0 && candidate.ArenaIndex < arenas.Count)
            {
                arenaName = arenas[candidate.ArenaIndex].Name;
                arenaType = arenas[candidate.ArenaIndex].FullName;
            }

            var id = entTable.GetOrAssignId(scopeId, ent, arenaName, arenaType, label, kind);

            if (candidate.IsPlayer)
                playerEntId = id;

            var distance = candidate.HasDistance ? candidate.Distance : (float?)null;
            page[i] = new(
                id, label, kind, desc.Subtitle, category, relevance, candidate.IsPlayer, distance,
                arenaName, arenaType, ent.ToString(), names.Length, names, memberBags);
        }

        if (offset == 0 && totalMatched == page.Length)
            BridgeEntFilter.SortSummaries(page, sortMode);

        return page;
    }
}
