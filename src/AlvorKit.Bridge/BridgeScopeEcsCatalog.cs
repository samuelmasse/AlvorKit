namespace AlvorKit;

/// <summary>Discovers deduplicated arenas, arena sources, and bags owned by one active scope without large copies.</summary>
internal static class BridgeScopeEcsCatalog
{
    /// <summary>Collects deduplicated arena, arena-source, and bag services cached in <paramref name="scope"/>.</summary>
    internal static void Collect(
        InjectorScope scope,
        out List<(string Name, Type Type, string FullName, IEntArena Arena)> arenas,
        out List<(Type Type, string ShortName, IEntIdxBag Bag)> bags)
    {
        arenas = [];
        bags = [];
        List<EntArenaEntry> sourceBuffer = [];

        foreach (var entry in scope.SnapshotInstances())
        {
            if (entry.Instance is IEntArena arena)
            {
                AddUniqueArena(arenas, BridgeComponentMeta.ShortTypeName(entry.ImplementationType), entry.ImplementationType, arena);
            }
            else if (entry.Instance is IEntArenaSource source)
            {
                sourceBuffer.Clear();
                source.CopyArenas(sourceBuffer);

                foreach (var child in sourceBuffer)
                    AddUniqueArena(arenas, child.Name, entry.ImplementationType, child.Arena);
            }
            else if (entry.Instance is IEntIdxBag bag)
            {
                bags.Add((entry.ImplementationType, BridgeComponentMeta.ShortTypeName(entry.ImplementationType), bag));
            }
        }
    }

    /// <summary>Builds wire summaries for all discovered arenas.</summary>
    internal static BridgeArenaInfo[] BuildArenaInfos(List<(string Name, Type Type, string FullName, IEntArena Arena)> arenas)
    {
        var result = new BridgeArenaInfo[arenas.Count];

        for (var i = 0; i < arenas.Count; i++)
        {
            var (name, _, fullName, arena) = arenas[i];
            result[i] = new(name, fullName, arena.IsAlive, arena.IsAlive ? arena.Allocated : 0);
        }

        return result;
    }

    /// <summary>Builds wire summaries for all discovered bags.</summary>
    internal static BridgeBagInfo[] BuildBagInfos(List<(Type Type, string ShortName, IEntIdxBag Bag)> bags)
    {
        var result = new BridgeBagInfo[bags.Count];

        for (var i = 0; i < bags.Count; i++)
        {
            var (type, _, bag) = bags[i];
            result[i] = new(type.FullName ?? type.Name, bag.Count);
        }

        return result;
    }

    /// <summary>Returns the O(1) sum of live allocations across alive arenas matching <paramref name="arenaFilter"/>.</summary>
    internal static int CountMatchingArenaEnts(
        List<(string Name, Type Type, string FullName, IEntArena Arena)> arenas,
        string? arenaFilter)
    {
        var total = 0;

        for (var i = 0; i < arenas.Count; i++)
        {
            var (name, type, _, arena) = arenas[i];

            if (arena.IsAlive && BridgeEntFilter.MatchesArena(name, type, arenaFilter))
                total += arena.Allocated;
        }

        return total;
    }

    /// <summary>Returns the O(1) sum of bag counts across bags matching <paramref name="bagFilter"/>.</summary>
    internal static int CountMatchingBagEnts(List<(Type Type, string ShortName, IEntIdxBag Bag)> bags, string bagFilter)
    {
        var total = 0;

        for (var i = 0; i < bags.Count; i++)
        {
            if (BridgeEntFilter.MatchesType(bags[i].Type, bagFilter))
                total += bags[i].Bag.Count;
        }

        return total;
    }

    /// <summary>Counts how many discovered bags match <paramref name="bagFilter"/>.</summary>
    internal static int CountMatchingBags(List<(Type Type, string ShortName, IEntIdxBag Bag)> bags, string bagFilter)
    {
        var count = 0;

        for (var i = 0; i < bags.Count; i++)
        {
            if (BridgeEntFilter.MatchesType(bags[i].Type, bagFilter))
                count++;
        }

        return count;
    }

    /// <summary>Builds a membership set for arenas matching <paramref name="arenaFilter"/> when combined with a bag filter.</summary>
    internal static HashSet<Ent> BuildArenaMembershipSet(
        List<(string Name, Type Type, string FullName, IEntArena Arena)> arenas,
        string arenaFilter)
    {
        var estimated = CountMatchingArenaEnts(arenas, arenaFilter);
        var set = new HashSet<Ent>(estimated);

        for (var i = 0; i < arenas.Count; i++)
        {
            var (name, type, _, arena) = arenas[i];

            if (!arena.IsAlive || !BridgeEntFilter.MatchesArena(name, type, arenaFilter))
                continue;

            foreach (var ent in arena.Ents)
                set.Add(ent);
        }

        return set;
    }

    /// <summary>Returns the short names of scoped bags containing <paramref name="ent"/> using O(1) membership checks.</summary>
    internal static string[] FindBagsForEnt(List<(Type Type, string ShortName, IEntIdxBag Bag)> bags, Ent ent)
    {
        List<string>? memberBags = null;

        for (var i = 0; i < bags.Count; i++)
        {
            var (_, shortName, bag) = bags[i];

            if (!bag.Contains(ent))
                continue;

            memberBags ??= [];
            memberBags.Add(shortName);
        }

        return memberBags == null ? [] : [.. memberBags];
    }

    /// <summary>Returns whether any bag containing <paramref name="ent"/> has a short name matching <paramref name="search"/>.</summary>
    internal static bool MatchesBagSearch(List<(Type Type, string ShortName, IEntIdxBag Bag)> bags, Ent ent, string search)
    {
        for (var i = 0; i < bags.Count; i++)
        {
            var (_, shortName, bag) = bags[i];

            if (shortName.Contains(search, StringComparison.OrdinalIgnoreCase) && bag.Contains(ent))
                return true;
        }

        return false;
    }

    /// <summary>Infers a fallback kind role from scoped bags containing <paramref name="ent"/> without allocating an array.</summary>
    internal static string? InferKindFromEntBags(List<(Type Type, string ShortName, IEntIdxBag Bag)> bags, Ent ent)
    {
        string? fallback = null;

        for (var i = 0; i < bags.Count; i++)
        {
            var (_, shortName, bag) = bags[i];

            if (!bag.Contains(ent))
                continue;

            var role = BridgeEntIdentity.TrimBagName(shortName);

            if (role is "Object" or "Model" or "Collider" or "Animation" or "Attachment" or "Shield")
            {
                fallback ??= role;
                continue;
            }

            if (role.Length > 0)
                return role;
        }

        return fallback;
    }

    /// <summary>Lazily resolves owning arena indices only for page candidates discovered via a bag filter.</summary>
    internal static void ResolvePageArenaIndices(
        List<(string Name, Type Type, string FullName, IEntArena Arena)> arenas,
        BridgeEntCandidate[] page)
    {
        Dictionary<Ent, int>? unresolved = null;

        for (var i = 0; i < page.Length; i++)
        {
            if (page[i].ArenaIndex >= 0)
                continue;

            unresolved ??= [with(page.Length)];
            unresolved.TryAdd(page[i].Ent, i);
        }

        if (unresolved == null || unresolved.Count == 0)
            return;

        var remaining = unresolved.Count;

        for (var arenaIndex = 0; arenaIndex < arenas.Count && remaining > 0; arenaIndex++)
        {
            var arena = arenas[arenaIndex].Arena;

            if (!arena.IsAlive)
                continue;

            foreach (var ent in arena.Ents)
            {
                if (!unresolved.TryGetValue(ent, out var slot))
                    continue;

                page[slot] = page[slot] with { ArenaIndex = arenaIndex };
                unresolved.Remove(ent);
                remaining--;

                if (remaining == 0)
                    break;
            }
        }
    }

    private static void AddUniqueArena(
        List<(string Name, Type Type, string FullName, IEntArena Arena)> arenas,
        string name,
        Type type,
        IEntArena arena)
    {
        for (var i = 0; i < arenas.Count; i++)
        {
            if (Equals(arenas[i].Arena, arena))
                return;
        }

        arenas.Add((name, type, type.FullName ?? type.Name, arena));
    }
}
