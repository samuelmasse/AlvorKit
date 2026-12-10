namespace AlvorKit;

/// <summary>Executes allocation-conscious arena or bag scans with bounded Top-K selection and sampled histograms.</summary>
internal class BridgeEntScanner(BridgeEntScanContext context, int estimatedTotal)
{
    private const int SampleTargetPerArena = 64;

    private readonly BridgeEntSummaryVisitor histogramVisitor = new();
    private readonly Dictionary<string, int> categories = [with(StringComparer.OrdinalIgnoreCase)];
    private readonly BridgeEntTopK topK = new(context.SortMode, context.Query.Offset, context.Query.Limit, estimatedTotal);
    private readonly BridgeEntSummaryVisitor? sampleVisitor = context.NeedsVisitEveryEnt ? null : new();
    private int totalLive;

    /// <summary>Gets the total number of live candidates scanned across matching arenas or bags.</summary>
    internal int TotalLive => totalLive;

    /// <summary>Gets the number of candidates that matched every active query filter.</summary>
    internal int Matched => topK.Matched;

    /// <summary>Gets the resolved sort mode used during scanning.</summary>
    internal BridgeEntSortMode SortMode => context.SortMode;

    /// <summary>Scans all matching live arenas or bags directly without copying candidates into intermediate collections.</summary>
    internal void Run(bool hasBagFilter)
    {
        if (!hasBagFilter)
            ScanArenas();
        else ScanBags();
    }

    /// <summary>Returns the bounded page slice of winning candidates.</summary>
    internal BridgeEntCandidate[] ExtractPage() => topK.ExtractPage();

    /// <summary>Returns distinct category names ordered by descending peak relevance.</summary>
    internal string[] BuildCategories() => BridgeEntIdentity.OrderCategories(categories);

    /// <summary>Returns the sorted component prevalence histogram across scanned candidates.</summary>
    internal BridgeComponentCount[] BuildHistogram() => histogramVisitor.BuildHistogram();

    private void ScanArenas()
    {
        var arenas = context.Arenas;

        for (var arenaIndex = 0; arenaIndex < arenas.Count; arenaIndex++)
        {
            var (name, type, _, arena) = arenas[arenaIndex];

            if (!arena.IsAlive || !BridgeEntFilter.MatchesArena(name, type, context.Query.Arena))
                continue;

            var arenaCount = 0;
            var sampleCount = 0;
            var stride = ComputeSampleStride(arena.Allocated);
            sampleVisitor?.ClearHistogram();

            foreach (var ent in arena.Ents)
            {
                var sampleForHistogram = !context.NeedsVisitEveryEnt && sampleVisitor != null && arenaCount % stride == 0;
                arenaCount++;
                var sequence = totalLive++;

                if (sampleForHistogram)
                    sampleCount++;

                EvaluateCandidate(ent, arenaIndex, sequence, sampleForHistogram);
            }

            if (sampleVisitor != null && sampleCount > 0)
                histogramVisitor.MergeScaledFrom(sampleVisitor, arenaCount, sampleCount);
        }
    }

    private void ScanBags()
    {
        var query = context.Query;
        var bags = context.Bags;
        var arenaFilterSet = !string.IsNullOrWhiteSpace(query.Arena)
            ? BridgeScopeEcsCatalog.BuildArenaMembershipSet(context.Arenas, query.Arena!)
            : null;
        var matchingBags = BridgeScopeEcsCatalog.CountMatchingBags(bags, query.Bag!);
        HashSet<Ent>? seen = matchingBags > 1 ? [] : null;

        for (var i = 0; i < bags.Count; i++)
        {
            var (type, _, bag) = bags[i];

            if (!BridgeEntFilter.MatchesType(type, query.Bag))
                continue;

            var bagCount = 0;
            var sampleCount = 0;
            var stride = ComputeSampleStride(bag.Count);
            sampleVisitor?.ClearHistogram();

            foreach (var member in bag.Ents)
            {
                if (!member.IsAlive)
                    continue;

                Ent ent = member;

                if (seen != null && !seen.Add(ent))
                    continue;

                if (arenaFilterSet != null && !arenaFilterSet.Contains(ent))
                    continue;

                var sampleForHistogram = !context.NeedsVisitEveryEnt && sampleVisitor != null && bagCount % stride == 0;
                bagCount++;
                var sequence = totalLive++;

                if (sampleForHistogram)
                    sampleCount++;

                EvaluateCandidate(ent, -1, sequence, sampleForHistogram);
            }

            if (sampleVisitor != null && sampleCount > 0)
                histogramVisitor.MergeScaledFrom(sampleVisitor, bagCount, sampleCount);
        }
    }

    private void EvaluateCandidate(Ent ent, int arenaIndex, int sequence, bool sampleForHistogram)
    {
        var isPlayer = context.PlayerEnt.HasValue && ent.Equals(context.PlayerEnt.Value);
        var classified = ClassifyEnt(ent, out var cls, out var desc, out var hasFullDesc);
        var activeVisitor = VisitIfNeeded(ent, classified, sampleForHistogram);
        ResolveMetadata(ent, isPlayer, classified, cls, desc, hasFullDesc, activeVisitor, out var category, out var relevance);

        BridgeEntInspector.RecordCategory(categories, category, relevance);

        if (BridgeEntFilter.IsExcludedCategory(category, context.Query.ExcludeCategory))
            return;

        if (!BridgeEntFilter.MatchesCategory(category, context.Query.Category))
            return;

        if (context.NeedsHas && !BridgeEntFilter.MatchesHas(activeVisitor!.CurrentComponents, context.Query.HasComponents))
            return;

        if (context.NeedsSearch && !MatchesSearch(ent, desc, activeVisitor!, category))
            return;

        if (topK.TryRejectWithoutDistance(isPlayer, relevance))
            return;

        BridgeEntTransform transform = default;
        var hasDistance = context.HasSpatial && context.SpatialView.TryGetTransform(context.Scope, ent, out transform);
        var distance = hasDistance ? (transform.Position - context.OriginPos).Length : 0f;
        topK.Offer(new(ent, arenaIndex, isPlayer, relevance, distance, hasDistance, sequence));
    }

    private bool ClassifyEnt(
        Ent ent,
        out BridgeEntClassification cls,
        out BridgeEntDescription desc,
        out bool hasFullDesc)
    {
        if (context.NeedsSearch)
        {
            cls = default;
            hasFullDesc = context.Extensions.TryDescribe(context.Scope, ent, out desc);
            return hasFullDesc;
        }

        return context.Extensions.TryClassify(context.Scope, ent, out cls, out desc, out hasFullDesc);
    }

    private BridgeEntSummaryVisitor? VisitIfNeeded(Ent ent, bool classified, bool sampleForHistogram)
    {
        if (context.NeedsVisitEveryEnt)
        {
            histogramVisitor.ResetForEnt(!classified, true);
            ent.Visit(histogramVisitor);
            return histogramVisitor;
        }

        if (sampleForHistogram && sampleVisitor != null)
        {
            sampleVisitor.ResetForEnt(!classified, true);
            ent.Visit(sampleVisitor);
            return sampleVisitor;
        }

        if (!classified)
        {
            histogramVisitor.ResetForEnt(true, false);
            ent.Visit(histogramVisitor);
            return histogramVisitor;
        }

        return null;
    }

    private void ResolveMetadata(
        Ent ent,
        bool isPlayer,
        bool classified,
        BridgeEntClassification cls,
        BridgeEntDescription desc,
        bool hasFullDesc,
        BridgeEntSummaryVisitor? activeVisitor,
        out string category,
        out int relevance)
    {
        if (!classified)
        {
            var fallbackKind = activeVisitor?.Kind ?? BridgeScopeEcsCatalog.InferKindFromEntBags(context.Bags, ent);
            category = BridgeEntIdentity.InferCategory(fallbackKind, isPlayer);
            relevance = BridgeEntInspector.ResolveRelevance(false, 0, category, isPlayer);
            return;
        }

        var rawCategory = hasFullDesc ? desc.Category : cls.Category;
        var rawRelevance = hasFullDesc ? desc.Relevance : cls.Relevance;

        if (!string.IsNullOrWhiteSpace(rawCategory))
            category = rawCategory;
        else category = InferFallbackCategory(ent, isPlayer, hasFullDesc ? desc.Kind : null, activeVisitor);

        relevance = BridgeEntInspector.ResolveRelevance(true, rawRelevance, category, isPlayer);
    }

    private bool MatchesSearch(Ent ent, BridgeEntDescription desc, BridgeEntSummaryVisitor visitor, string category)
    {
        var search = context.Query.Search!;
        context.EntTable.TryGetId(context.ScopeId, ent, out var existingId);
        var label = desc.Label ?? visitor.Label;
        var rawLabel = desc.Label ?? visitor.RawLabel;
        var kind = desc.Kind ?? visitor.Kind ?? BridgeScopeEcsCatalog.InferKindFromEntBags(context.Bags, ent);
        var comps = visitor.CurrentComponents;

        if (BridgeEntFilter.MatchesSearchFields(existingId, label, rawLabel, kind, desc.Subtitle, category, comps, search))
            return true;

        if (BridgeScopeEcsCatalog.MatchesBagSearch(context.Bags, ent, search))
            return true;

        return ent.ToString().Contains(search, StringComparison.OrdinalIgnoreCase);
    }

    private string InferFallbackCategory(Ent ent, bool isPlayer, string? descKind, BridgeEntSummaryVisitor? visitor)
    {
        var inferredKind = descKind ?? visitor?.Kind ?? BridgeScopeEcsCatalog.InferKindFromEntBags(context.Bags, ent);
        return BridgeEntIdentity.InferCategory(inferredKind, isPlayer);
    }

    private static int ComputeSampleStride(int count) =>
        count <= SampleTargetPerArena ? 1 : Math.Max(1, count / SampleTargetPerArena);
}
