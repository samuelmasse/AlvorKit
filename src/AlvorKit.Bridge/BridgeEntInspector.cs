namespace AlvorKit;

/// <summary>Inspects scoped <see cref="IEntArena"/>, <see cref="IEntArenaSource"/>, and <see cref="IEntIdxBag"/> services.</summary>
internal static class BridgeEntInspector
{
    private const int ExactHistogramLimit = 1024;

    /// <summary>Builds a filtered, relevance-sorted, paginated ECS listing for <paramref name="scopeId"/>.</summary>
    internal static BridgeScopeEnts? InspectScopeEnts(
        InjectorScopeGraph graph,
        BridgeEntTable entTable,
        BridgeExtensions extensions,
        long scopeId,
        BridgeEntQuery query)
    {
        var targetNode = FindScopeNode(graph, scopeId);

        if (targetNode == null)
            return null;

        if (!graph.TryGetActiveScope(targetNode.Id, out var scope))
        {
            return new(
                targetNode.Id.Value, targetNode.ScopeType, targetNode.Label, targetNode.Lifecycle.ToString(),
                null, false, false, extensions.HasFrameCapture, false, [], [], [], [], [], 0, 0, query.Offset, query.Limit, []);
        }

        BridgeScopeEcsCatalog.Collect(scope, out var arenas, out var bags);
        var arenaInfos = BridgeScopeEcsCatalog.BuildArenaInfos(arenas);
        var bagInfos = BridgeScopeEcsCatalog.BuildBagInfos(bags);
        var hasBagFilter = !string.IsNullOrWhiteSpace(query.Bag);
        var estimatedTotal = hasBagFilter
            ? BridgeScopeEcsCatalog.CountMatchingBagEnts(bags, query.Bag!)
            : BridgeScopeEcsCatalog.CountMatchingArenaEnts(arenas, query.Arena);

        var hasSpatial = extensions.TryCaptureCamera(scope, out var spatialView, out var camera);
        var playerEnt = hasSpatial && camera.PlayerEnt is { IsAlive: true } pe ? pe : (Ent?)null;
        var originPos = hasSpatial ? ResolveOrigin(scope, spatialView, camera, playerEnt) : Vec3.Zero;
        string? playerEntId = playerEnt.HasValue ? entTable.GetOrAssignId(scopeId, playerEnt.Value) : null;

        var needsSearch = !string.IsNullOrWhiteSpace(query.Search);
        var needsHas = query.HasComponents.Length > 0;
        var needsVisitEveryEnt = needsHas || needsSearch || estimatedTotal <= ExactHistogramLimit;
        var sortMode = BridgeEntTopK.ParseSortMode(query.Sort);
        var scanContext = new BridgeEntScanContext(
            scope, scopeId, arenas, bags, entTable, extensions, query, playerEnt,
            hasSpatial, spatialView, originPos, needsSearch, needsHas, needsVisitEveryEnt, sortMode);
        var scanner = new BridgeEntScanner(scanContext, estimatedTotal);
        scanner.Run(hasBagFilter);

        entTable.PruneDead(scopeId, scanner.TotalLive);

        var hasUi = BridgeUiInspector.HasUi(graph, extensions, scopeId);
        var hasGpu = extensions.HasGpu(scope);
        var sections = extensions.Runtime.CollectSections(scope);
        var page = BridgeEntPageMaterializer.Materialize(
            scope, scopeId, scanner.ExtractPage(), arenas, bags, entTable, extensions,
            scanner.SortMode, query.Offset, scanner.Matched, ref playerEntId);

        return new(
            scopeId, targetNode.ScopeType, targetNode.Label, targetNode.Lifecycle.ToString(),
            playerEntId, hasSpatial, hasUi, extensions.HasFrameCapture, hasGpu, sections,
            scanner.BuildCategories(), arenaInfos, bagInfos, scanner.BuildHistogram(),
            scanner.TotalLive, scanner.Matched, query.Offset, query.Limit, page);
    }

    /// <summary>Builds a full component inspection snapshot for one live Ent, or null if unknown or disposed.</summary>
    internal static BridgeEntDetail? InspectEnt(
        InjectorScopeGraph graph,
        BridgeEntTable entTable,
        BridgeExtensions extensions,
        long scopeId,
        string entId)
    {
        var targetNode = FindScopeNode(graph, scopeId);

        if (targetNode == null || !graph.TryGetActiveScope(targetNode.Id, out var scope))
            return null;

        if (!entTable.TryResolve(scopeId, entId, out var record))
            return null;

        var ent = record.Ent;
        BridgeScopeEcsCatalog.Collect(scope, out _, out var bags);
        var memberBags = BridgeScopeEcsCatalog.FindBagsForEnt(bags, ent);

        var hasSpatial = extensions.TryCaptureCamera(scope, out var spatialView, out var camera);
        var isPlayer = hasSpatial && camera.PlayerEnt is { IsAlive: true } pe && ent.Equals(pe);
        var hasDesc = extensions.TryDescribe(scope, ent, out var desc);
        string? label = desc.Label;
        string? kind = desc.Kind;

        if (!hasDesc)
        {
            var summaryVisitor = new BridgeEntSummaryVisitor();
            summaryVisitor.ResetForEnt(true, false);
            ent.Visit(summaryVisitor);
            label ??= summaryVisitor.Label;
            kind ??= summaryVisitor.Kind;
        }

        label ??= record.Label;
        kind ??= record.Kind ?? BridgeEntIdentity.InferKindFromBags(memberBags);

        var category = desc.Category ?? BridgeEntIdentity.InferCategory(kind, memberBags, isPlayer);
        var relevance = ResolveRelevance(hasDesc, desc.Relevance, category, isPlayer);
        var resolvedId = entTable.GetOrAssignId(scopeId, ent, record.ArenaName, record.ArenaType, label, kind);

        float[]? position = null;
        float[]? forward = null;
        float? radius = null;

        if (hasSpatial && spatialView.TryGetTransform(scope, ent, out var transform))
        {
            position = ToFloat3(transform.Position);
            forward = transform.Forward.HasValue ? ToFloat3(transform.Forward.Value) : null;
            radius = transform.Radius;
        }

        var detailVisitor = new BridgeEntDetailVisitor(scopeId, entTable, extensions);
        ent.Visit(detailVisitor);
        var components = detailVisitor.BuildSorted();

        return new(
            scopeId, resolvedId, label, kind, desc.Subtitle, category, relevance, isPlayer,
            position, forward, radius, ent.IsAlive, record.ArenaName, record.ArenaType,
            ent.ToString(), memberBags, components.Length, components);
    }

    /// <summary>Finds a tracked scope node snapshot by numeric scope identifier.</summary>
    internal static InjectorScopeGraphNodeSnapshot? FindScopeNode(InjectorScopeGraph graph, long scopeId)
    {
        foreach (var candidate in graph.Snapshot(true).Nodes)
        {
            if (candidate.Id.Value == scopeId)
                return candidate;
        }

        return null;
    }

    /// <summary>Resolves final relevance priority while ensuring the active player always sorts first.</summary>
    internal static int ResolveRelevance(bool hasDesc, int descRelevance, string category, bool isPlayer)
    {
        if (isPlayer)
            return Math.Max(1000, descRelevance);

        return hasDesc ? descRelevance : BridgeEntIdentity.InferRelevance(category, false);
    }

    /// <summary>Records the peak relevance observed for <paramref name="category"/> in a case-insensitive map.</summary>
    internal static void RecordCategory(Dictionary<string, int> categories, string category, int relevance)
    {
        if (!categories.TryGetValue(category, out var existing) || relevance > existing)
            categories[category] = relevance;
    }

    /// <summary>Converts a <see cref="Vec3"/> into a compact wire-safe three-element array.</summary>
    internal static float[] ToFloat3(Vec3 value) => [value.X, value.Y, value.Z];

    private static Vec3 ResolveOrigin(
        InjectorScope scope,
        IBridgeSpatialView spatialView,
        BridgeCameraSnapshot camera,
        Ent? playerEnt)
    {
        if (playerEnt.HasValue && spatialView.TryGetTransform(scope, playerEnt.Value, out var transform))
            return transform.Position;

        return camera.Position;
    }
}
