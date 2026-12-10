namespace AlvorKit;

/// <summary>Builds 3D spatial snapshots with camera pose, frustum projection, and Ent relationship links.</summary>
internal static class BridgeSpatialInspector
{
    private const int MinLinkRelevance = 500;

    /// <summary>Captures a 3D spatial snapshot for <paramref name="scopeId"/>, or null if the scope does not exist.</summary>
    internal static BridgeSpatialSnapshot? InspectSpatial(
        InjectorScopeGraph graph,
        BridgeEntTable entTable,
        BridgeExtensions extensions,
        long scopeId,
        BridgeEntQuery query)
    {
        var targetNode = BridgeEntInspector.FindScopeNode(graph, scopeId);

        if (targetNode == null)
            return null;

        if (!graph.TryGetActiveScope(targetNode.Id, out var scope))
            return EmptySnapshot(targetNode, extensions.HasFrameCapture);

        BridgeScopeEcsCatalog.Collect(scope, out var arenas, out var bags);
        var bagInfos = BridgeScopeEcsCatalog.BuildBagInfos(bags);

        if (!extensions.TryCaptureCamera(scope, out var spatialView, out var camera))
            return NoCameraSnapshot(targetNode, extensions.HasFrameCapture, bagInfos);

        var playerEnt = camera.PlayerEnt is { IsAlive: true } pe ? pe : (Ent?)null;
        string? playerEntId = playerEnt.HasValue ? entTable.GetOrAssignId(scopeId, playerEnt.Value) : null;
        BridgeSpatialCameraMath.ComputeCameraBasis(camera, out var fwd, out var right, out var up, out var tanHalfV, out var tanHalfH);

        var needsSearch = !string.IsNullOrWhiteSpace(query.Search);
        var needsComponentFilter = query.HasComponents.Length > 0 || needsSearch;
        BridgeEntSummaryVisitor? visitor = null;
        var linkVisitor = new BridgeSpatialLinkVisitor(scopeId, entTable);
        var categories = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        List<BridgeSpatialEnt> spatialEnts = [];
        var totalSpatial = 0;
        var totalLive = 0;

        if (string.IsNullOrWhiteSpace(query.Bag))
        {
            for (var i = 0; i < arenas.Count; i++)
            {
                var (arenaName, type, arenaType, arena) = arenas[i];

                if (!arena.IsAlive || !BridgeEntFilter.MatchesArena(arenaName, type, query.Arena))
                    continue;

                foreach (var ent in arena.Ents)
                {
                    totalLive++;
                    TryCollectSpatialEnt(
                        scope, scopeId, ent, arenaName, arenaType, playerEnt, spatialView, camera,
                        fwd, right, up, tanHalfV, tanHalfH, bags, entTable, extensions, query,
                        needsSearch, needsComponentFilter, ref visitor, linkVisitor, categories,
                        spatialEnts, ref totalSpatial, ref playerEntId);
                }
            }
        }
        else
        {
            var arenaFilterSet = !string.IsNullOrWhiteSpace(query.Arena)
                ? BridgeScopeEcsCatalog.BuildArenaMembershipSet(arenas, query.Arena!)
                : null;
            HashSet<Ent>? seen = BridgeScopeEcsCatalog.CountMatchingBags(bags, query.Bag!) > 1 ? [] : null;

            for (var i = 0; i < bags.Count; i++)
            {
                var (type, _, bag) = bags[i];

                if (!BridgeEntFilter.MatchesType(type, query.Bag))
                    continue;

                foreach (var member in bag.Ents)
                {
                    if (!member.IsAlive)
                        continue;

                    Ent ent = member;

                    if (seen != null && !seen.Add(ent))
                        continue;

                    if (arenaFilterSet != null && !arenaFilterSet.Contains(ent))
                        continue;

                    totalLive++;
                    TryCollectSpatialEnt(
                        scope, scopeId, ent, null, null, playerEnt, spatialView, camera,
                        fwd, right, up, tanHalfV, tanHalfH, bags, entTable, extensions, query,
                        needsSearch, needsComponentFilter, ref visitor, linkVisitor, categories,
                        spatialEnts, ref totalSpatial, ref playerEntId);
                }
            }
        }

        entTable.PruneDead(scopeId, totalLive);
        spatialEnts.Sort(CompareSpatialEnt);

        var wireCamera = new BridgeSpatialCamera(
            BridgeEntInspector.ToFloat3(camera.Position),
            BridgeEntInspector.ToFloat3(fwd),
            BridgeEntInspector.ToFloat3(up),
            BridgeEntInspector.ToFloat3(BridgeSpatialCameraMath.NormalizeOrDefault(camera.WorldUp, Vec3.UnitY)),
            camera.VerticalFovRadians,
            Math.Max(1, camera.ViewportWidth),
            Math.Max(1, camera.ViewportHeight),
            playerEntId);

        return new(
            scopeId, targetNode.ScopeType, targetNode.Label, targetNode.Lifecycle.ToString(),
            true, extensions.HasFrameCapture, wireCamera, bagInfos,
            BridgeEntIdentity.OrderCategories(categories), totalSpatial, [.. spatialEnts]);
    }

    private static void TryCollectSpatialEnt(
        InjectorScope scope,
        long scopeId,
        Ent ent,
        string? arenaName,
        string? arenaType,
        Ent? playerEnt,
        IBridgeSpatialView spatialView,
        BridgeCameraSnapshot camera,
        Vec3 fwd,
        Vec3 right,
        Vec3 up,
        float tanHalfV,
        float tanHalfH,
        List<(Type Type, string ShortName, IEntIdxBag Bag)> bags,
        BridgeEntTable entTable,
        BridgeExtensions extensions,
        BridgeEntQuery query,
        bool needsSearch,
        bool needsComponentFilter,
        ref BridgeEntSummaryVisitor? visitor,
        BridgeSpatialLinkVisitor linkVisitor,
        Dictionary<string, int> categories,
        List<BridgeSpatialEnt> spatialEnts,
        ref int totalSpatial,
        ref string? playerEntId)
    {
        if (!spatialView.TryGetTransform(scope, ent, out var transform))
            return;

        totalSpatial++;
        var isPlayer = playerEnt.HasValue && ent.Equals(playerEnt.Value);
        var hasDesc = extensions.TryDescribe(scope, ent, out var desc);
        string? label = desc.Label;
        string? rawLabel = desc.Label;
        string? kind = desc.Kind;
        var subtitle = desc.Subtitle;
        string[] bagList = [];

        if (!hasDesc || needsComponentFilter)
        {
            visitor ??= new();
            visitor.ResetForEnt(!hasDesc, false);
            ent.Visit(visitor);
            bagList = BridgeScopeEcsCatalog.FindBagsForEnt(bags, ent);
            label ??= visitor.Label;
            rawLabel ??= visitor.RawLabel;
            kind ??= visitor.Kind ?? BridgeEntIdentity.InferKindFromBags(bagList);
        }

        var category = desc.Category ?? BridgeEntIdentity.InferCategory(kind, bagList, isPlayer);
        var relevance = BridgeEntInspector.ResolveRelevance(hasDesc, desc.Relevance, category, isPlayer);

        BridgeEntInspector.RecordCategory(categories, category, relevance);

        if (BridgeEntFilter.IsExcludedCategory(category, query.ExcludeCategory))
            return;

        if (!BridgeEntFilter.MatchesCategory(category, query.Category))
            return;

        if (query.HasComponents.Length > 0 && !BridgeEntFilter.MatchesHas(visitor!.CurrentComponents, query.HasComponents))
            return;

        var id = entTable.GetOrAssignId(scopeId, ent, arenaName, arenaType, label, kind);

        if (isPlayer)
            playerEntId = id;

        if (needsSearch && !BridgeEntFilter.MatchesSearch(
                id, label, rawLabel, kind, subtitle, category,
                ent.ToString(), visitor!.CurrentComponents, bagList, query.Search!))
        {
            return;
        }

        var rel = transform.Position - camera.Position;
        var distance = rel.Length;
        BridgeSpatialCameraMath.ProjectPoint(rel, fwd, right, up, tanHalfV, tanHalfH, out var inFrustum, out var sx, out var sy);

        BridgeSpatialLink[] links = [];

        if (isPlayer || relevance >= MinLinkRelevance)
        {
            linkVisitor.Reset(ent);
            ent.Visit(linkVisitor);
            links = linkVisitor.BuildLinks();
        }

        if (bagList.Length == 0 && bags.Count > 0)
            bagList = BridgeScopeEcsCatalog.FindBagsForEnt(bags, ent);

        spatialEnts.Add(new(
            id, label, kind, subtitle, category, relevance, isPlayer,
            BridgeEntInspector.ToFloat3(transform.Position),
            transform.Forward.HasValue ? BridgeEntInspector.ToFloat3(transform.Forward.Value) : null,
            transform.Radius,
            transform.WorldBox.HasValue ? BridgeEntInspector.ToFloat3(transform.WorldBox.Value.Min) : null,
            transform.WorldBox.HasValue ? BridgeEntInspector.ToFloat3(transform.WorldBox.Value.Max) : null,
            distance, inFrustum, sx, sy, bagList, links));
    }

    private static int CompareSpatialEnt(BridgeSpatialEnt left, BridgeSpatialEnt right)
    {
        var byPlayer = right.IsPlayer.CompareTo(left.IsPlayer);

        if (byPlayer != 0)
            return byPlayer;

        var byRelevance = right.Relevance.CompareTo(left.Relevance);

        if (byRelevance != 0)
            return byRelevance;

        var byDistance = left.Distance.CompareTo(right.Distance);
        return byDistance != 0 ? byDistance : StringComparer.Ordinal.Compare(left.Id, right.Id);
    }

    private static BridgeSpatialSnapshot EmptySnapshot(InjectorScopeGraphNodeSnapshot node, bool hasFrameCapture) =>
        new(node.Id.Value, node.ScopeType, node.Label, node.Lifecycle.ToString(), false, hasFrameCapture, null, [], [], 0, []);

    private static BridgeSpatialSnapshot NoCameraSnapshot(
        InjectorScopeGraphNodeSnapshot node,
        bool hasFrameCapture,
        BridgeBagInfo[] bags) =>
        new(node.Id.Value, node.ScopeType, node.Label, node.Lifecycle.ToString(), false, hasFrameCapture, null, bags, [], 0, []);
}
