namespace AlvorKit;

/// <summary>Parses and evaluates query filters for scoped ECS and spatial inspection endpoints.</summary>
internal static class BridgeEntFilter
{
    private const int DefaultLimit = 100;
    private const int MaxLimit = 500;

    /// <summary>Parses query string filters, sort order, and pagination for ECS inspection endpoints.</summary>
    internal static BridgeEntQuery Parse(BridgeHttpRequest request)
    {
        var arena = request.GetQueryString("arena");
        var bag = request.GetQueryString("bag");
        var category = SplitTokens(request.GetQueryString("category"));
        var exclude = SplitTokens(request.GetQueryString("exclude"));
        var hasComponents = SplitTokens(request.GetQueryString("has"));
        var search = request.GetQueryString("q");
        var sort = request.GetQueryString("sort");
        var offset = Math.Max(0, (int)Math.Min(int.MaxValue, request.GetQueryInt64("offset")));
        var rawLimit = request.GetQueryInt64("limit");
        var limit = rawLimit <= 0 ? DefaultLimit : (int)Math.Min(MaxLimit, rawLimit);

        return new(arena, bag, category, exclude, hasComponents, search, sort, offset, limit);
    }

    /// <summary>Returns whether an Ent's category is excluded by an optional pre-parsed exclusion list.</summary>
    internal static bool IsExcludedCategory(string? category, string[] excludeFilter)
    {
        if (excludeFilter.Length == 0 || string.IsNullOrWhiteSpace(category))
            return false;

        return MatchesCategory(category, excludeFilter);
    }

    /// <summary>Returns whether a CLR type matches an optional full or short type name filter.</summary>
    internal static bool MatchesType(Type type, string? filter)
    {
        if (string.IsNullOrWhiteSpace(filter))
            return true;

        var fullName = type.FullName ?? type.Name;
        var matchesFull = fullName.Equals(filter, StringComparison.OrdinalIgnoreCase);
        var matchesShort = BridgeComponentMeta.ShortTypeName(type).Equals(filter, StringComparison.OrdinalIgnoreCase);
        return matchesFull || matchesShort;
    }

    /// <summary>Returns whether an Ent's category matches an optional pre-parsed category list.</summary>
    internal static bool MatchesCategory(string? category, string[] filter)
    {
        if (filter.Length == 0)
            return true;

        if (string.IsNullOrWhiteSpace(category))
            return false;

        for (var i = 0; i < filter.Length; i++)
        {
            if (category.Equals(filter[i], StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    /// <summary>Returns whether <paramref name="components"/> satisfies every required component filter.</summary>
    internal static bool MatchesHas(List<string> components, string[] required)
    {
        for (var i = 0; i < required.Length; i++)
        {
            var needle = required[i];
            var found = false;

            for (var j = 0; j < components.Count; j++)
            {
                if (ComponentNameMatches(components[j], needle))
                {
                    found = true;
                    break;
                }
            }

            if (!found)
                return false;
        }

        return true;
    }

    /// <summary>Returns whether an arena display name or CLR type matches an optional filter.</summary>
    internal static bool MatchesArena(string name, Type type, string? filter)
    {
        if (string.IsNullOrWhiteSpace(filter))
            return true;

        return name.Equals(filter, StringComparison.OrdinalIgnoreCase) || MatchesType(type, filter);
    }

    /// <summary>Returns whether free-text search matches ID, identity, subtitle, category, or component names.</summary>
    internal static bool MatchesSearchFields(
        string? id,
        string? label,
        string? rawLabel,
        string? kind,
        string? subtitle,
        string? category,
        List<string> components,
        string search)
    {
        if (ContainsText(id, search) || ContainsText(label, search) || ContainsText(rawLabel, search))
            return true;

        if (ContainsText(kind, search) || ContainsText(subtitle, search) || ContainsText(category, search))
            return true;

        for (var i = 0; i < components.Count; i++)
        {
            if (components[i].Contains(search, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    /// <summary>Returns whether free-text search matches an Ent's ID, identity, subtitle, summary, components, or bags.</summary>
    internal static bool MatchesSearch(
        string? id,
        string? label,
        string? rawLabel,
        string? kind,
        string? subtitle,
        string? category,
        string summary,
        List<string> components,
        string[] bags,
        string search)
    {
        if (MatchesSearchFields(id, label, rawLabel, kind, subtitle, category, components, search))
            return true;

        if (summary.Contains(search, StringComparison.OrdinalIgnoreCase))
            return true;

        for (var i = 0; i < bags.Length; i++)
        {
            if (bags[i].Contains(search, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    /// <summary>Sorts a materialized page of summaries by relevance (default), distance, or Bridge identifier order.</summary>
    internal static void SortSummaries(BridgeEntSummary[] items, BridgeEntSortMode sortMode)
    {
        if (items.Length <= 1 || sortMode == BridgeEntSortMode.Id)
            return;

        if (sortMode == BridgeEntSortMode.Distance)
            items.AsSpan().Sort(CompareByDistance);
        else items.AsSpan().Sort(CompareByRelevance);
    }

    private static string[] SplitTokens(string? raw) =>
        string.IsNullOrWhiteSpace(raw)
            ? []
            : raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static bool ContainsText(string? value, string search) =>
        value != null && value.Contains(search, StringComparison.OrdinalIgnoreCase);

    private static bool ComponentNameMatches(string displayName, string filter)
    {
        if (displayName.Equals(filter, StringComparison.OrdinalIgnoreCase))
            return true;

        var dot = displayName.LastIndexOf('.');

        if (dot >= 0 && displayName.AsSpan(dot + 1).Equals(filter, StringComparison.OrdinalIgnoreCase))
            return true;

        return displayName.Contains(filter, StringComparison.OrdinalIgnoreCase);
    }

    private static int CompareByRelevance(BridgeEntSummary left, BridgeEntSummary right)
    {
        var byPlayer = right.IsPlayer.CompareTo(left.IsPlayer);

        if (byPlayer != 0)
            return byPlayer;

        var byRelevance = right.Relevance.CompareTo(left.Relevance);

        if (byRelevance != 0)
            return byRelevance;

        var byDistance = CompareNullableDistance(left.Distance, right.Distance);

        if (byDistance != 0)
            return byDistance;

        var byLabel = CompareNullableText(left.Label, right.Label);
        return byLabel != 0 ? byLabel : StringComparer.Ordinal.Compare(left.Id, right.Id);
    }

    private static int CompareByDistance(BridgeEntSummary left, BridgeEntSummary right)
    {
        var byPlayer = right.IsPlayer.CompareTo(left.IsPlayer);

        if (byPlayer != 0)
            return byPlayer;

        var byDistance = CompareNullableDistance(left.Distance, right.Distance);

        if (byDistance != 0)
            return byDistance;

        var byRelevance = right.Relevance.CompareTo(left.Relevance);
        return byRelevance != 0 ? byRelevance : StringComparer.Ordinal.Compare(left.Id, right.Id);
    }

    private static int CompareNullableDistance(float? left, float? right)
    {
        if (left.HasValue && right.HasValue)
            return left.Value.CompareTo(right.Value);

        if (left.HasValue)
            return -1;

        return right.HasValue ? 1 : 0;
    }

    private static int CompareNullableText(string? left, string? right)
    {
        if (left != null && right != null)
            return StringComparer.OrdinalIgnoreCase.Compare(left, right);

        if (left != null)
            return -1;

        return right != null ? 1 : 0;
    }
}
