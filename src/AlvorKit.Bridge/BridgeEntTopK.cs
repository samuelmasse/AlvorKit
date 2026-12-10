namespace AlvorKit;

/// <summary>Bounded Top-K selector that keeps only the candidates needed for a requested Ent page window.</summary>
internal class BridgeEntTopK(BridgeEntSortMode sortMode, int offset, int limit, int estimatedCount)
{
    private const int InitialHeapCap = 1024;

    private static readonly Comparison<BridgeEntCandidate> RelevanceComparison = CompareByRelevance;
    private static readonly Comparison<BridgeEntCandidate> DistanceComparison = CompareByDistance;

    private readonly int capacity = ComputeCapacity(sortMode, offset, limit);
    private readonly List<BridgeEntCandidate> items = CreateBuffer(sortMode, offset, limit, estimatedCount);
    private int matched;

    /// <summary>Gets the total number of matched candidates offered across the scan.</summary>
    internal int Matched => matched;

    /// <summary>Parses a query sort token into a typed <see cref="BridgeEntSortMode"/>.</summary>
    internal static BridgeEntSortMode ParseSortMode(string? sortMode)
    {
        if (string.Equals(sortMode, "id", StringComparison.OrdinalIgnoreCase))
            return BridgeEntSortMode.Id;

        if (string.Equals(sortMode, "distance", StringComparison.OrdinalIgnoreCase))
            return BridgeEntSortMode.Distance;

        return BridgeEntSortMode.Relevance;
    }

    /// <summary>Fast-rejects a relevance-sorted candidate before computing spatial distance when it cannot enter the page.</summary>
    internal bool TryRejectWithoutDistance(bool isPlayer, int relevance)
    {
        if (sortMode == BridgeEntSortMode.Id)
        {
            if (matched >= offset && items.Count < limit)
                return false;

            matched++;
            return true;
        }

        if (sortMode != BridgeEntSortMode.Relevance || capacity <= 0 || items.Count < capacity)
            return false;

        var worst = items[0];

        if (isPlayer && !worst.IsPlayer)
            return false;

        var worseThanWorst = (!isPlayer && worst.IsPlayer) || relevance < worst.Relevance;

        if (!worseThanWorst)
            return false;

        matched++;
        return true;
    }

    /// <summary>Offers one matched candidate, retaining it only if it can enter the target page window.</summary>
    internal void Offer(in BridgeEntCandidate candidate)
    {
        var rank = matched++;

        if (sortMode == BridgeEntSortMode.Id)
        {
            if (rank >= offset && items.Count < limit)
                items.Add(candidate);

            return;
        }

        if (capacity <= 0)
            return;

        if (items.Count < capacity)
        {
            items.Add(candidate);
            SiftUp(items.Count - 1);
            return;
        }

        if (Compare(candidate, items[0]) >= 0)
            return;

        items[0] = candidate;
        SiftDown(0);
    }

    /// <summary>Extracts the ordered slice of candidates for the configured offset and limit.</summary>
    internal BridgeEntCandidate[] ExtractPage()
    {
        if (sortMode == BridgeEntSortMode.Id)
            return [.. items];

        if (offset >= items.Count || limit <= 0)
            return [];

        var span = CollectionsMarshal.AsSpan(items);
        span.Sort(sortMode == BridgeEntSortMode.Distance ? DistanceComparison : RelevanceComparison);

        var count = Math.Min(limit, items.Count - offset);
        var page = new BridgeEntCandidate[count];
        span.Slice(offset, count).CopyTo(page);
        return page;
    }

    private int Compare(in BridgeEntCandidate left, in BridgeEntCandidate right) =>
        sortMode == BridgeEntSortMode.Distance ? CompareByDistance(left, right) : CompareByRelevance(left, right);

    private void SiftUp(int index)
    {
        while (index > 0)
        {
            var parent = (index - 1) >> 1;

            if (Compare(items[index], items[parent]) <= 0)
                break;

            (items[index], items[parent]) = (items[parent], items[index]);
            index = parent;
        }
    }

    private void SiftDown(int index)
    {
        var count = items.Count;

        while (true)
        {
            var left = (index << 1) + 1;

            if (left >= count)
                break;

            var worst = left;
            var right = left + 1;

            if (right < count && Compare(items[right], items[left]) > 0)
                worst = right;

            if (Compare(items[index], items[worst]) >= 0)
                break;

            (items[index], items[worst]) = (items[worst], items[index]);
            index = worst;
        }
    }

    private static int ComputeCapacity(BridgeEntSortMode mode, int offset, int limit)
    {
        if (mode == BridgeEntSortMode.Id)
            return Math.Max(0, limit);

        var end = (long)Math.Max(0, offset) + Math.Max(0, limit);
        return (int)Math.Min(int.MaxValue, end);
    }

    private static List<BridgeEntCandidate> CreateBuffer(BridgeEntSortMode mode, int offset, int limit, int estimatedCount)
    {
        var cap = ComputeCapacity(mode, offset, limit);
        var bounded = estimatedCount > 0 ? Math.Min(cap, estimatedCount) : cap;
        return [with(Math.Clamp(bounded, 0, InitialHeapCap))];
    }

    private static int CompareByRelevance(BridgeEntCandidate left, BridgeEntCandidate right)
    {
        var byPlayer = right.IsPlayer.CompareTo(left.IsPlayer);

        if (byPlayer != 0)
            return byPlayer;

        var byRelevance = right.Relevance.CompareTo(left.Relevance);

        if (byRelevance != 0)
            return byRelevance;

        var byDistance = CompareDistance(left, right);
        return byDistance != 0 ? byDistance : left.Sequence.CompareTo(right.Sequence);
    }

    private static int CompareByDistance(BridgeEntCandidate left, BridgeEntCandidate right)
    {
        var byPlayer = right.IsPlayer.CompareTo(left.IsPlayer);

        if (byPlayer != 0)
            return byPlayer;

        var byDistance = CompareDistance(left, right);

        if (byDistance != 0)
            return byDistance;

        var byRelevance = right.Relevance.CompareTo(left.Relevance);
        return byRelevance != 0 ? byRelevance : left.Sequence.CompareTo(right.Sequence);
    }

    private static int CompareDistance(BridgeEntCandidate left, BridgeEntCandidate right)
    {
        if (left.HasDistance && right.HasDistance)
            return left.Distance.CompareTo(right.Distance);

        if (left.HasDistance)
            return -1;

        return right.HasDistance ? 1 : 0;
    }
}
