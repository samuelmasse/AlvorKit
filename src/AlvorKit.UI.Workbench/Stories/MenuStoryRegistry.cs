namespace AlvorKit;

/// <summary>Stores registered <see cref="IMenuStory"/> entries and supports exact, category, and glob-pattern queries.</summary>
public class MenuStoryRegistry
{
    private readonly List<IMenuStory> ordered = [];
    private readonly Dictionary<string, IMenuStory> byId = [with(StringComparer.OrdinalIgnoreCase)];

    /// <summary>Gets all registered stories in registration order.</summary>
    public IReadOnlyList<IMenuStory> Stories => ordered;

    /// <summary>Gets the total number of registered stories.</summary>
    public int Count => ordered.Count;

    /// <summary>Registers <paramref name="story"/>, replacing any existing entry with the same identifier.</summary>
    public void Register(IMenuStory story)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(story.Id);

        if (byId.TryGetValue(story.Id, out var existing))
        {
            var index = ordered.IndexOf(existing);

            if (index >= 0)
                ordered[index] = story;
            else ordered.Add(story);
        }
        else ordered.Add(story);

        byId[story.Id] = story;
    }

    /// <summary>Registers a delegate-backed story without a play hook.</summary>
    public void Register(string id, string category, bool isReferenceGallery, Action<WorkbenchStoryContext> mount) =>
        Register(new MenuStory(id, category, isReferenceGallery, mount));

    /// <summary>Registers a delegate-backed story without a play hook and with explicit no-scroll enforcement.</summary>
    public void Register(
        string id,
        string category,
        bool isReferenceGallery,
        bool expectNoScrollOverflow,
        Action<WorkbenchStoryContext> mount) =>
        Register(new MenuStory(id, category, isReferenceGallery, expectNoScrollOverflow, mount));

    /// <summary>Registers a delegate-backed story with a post-mount play hook.</summary>
    public void Register(
        string id,
        string category,
        bool isReferenceGallery,
        Action<WorkbenchStoryContext> mount,
        Action<WorkbenchDriver> play) =>
        Register(new MenuStory(id, category, isReferenceGallery, mount, play));

    /// <summary>Registers a delegate-backed story with a post-mount play hook and explicit no-scroll enforcement.</summary>
    public void Register(
        string id,
        string category,
        bool isReferenceGallery,
        bool expectNoScrollOverflow,
        Action<WorkbenchStoryContext> mount,
        Action<WorkbenchDriver> play) =>
        Register(new MenuStory(id, category, isReferenceGallery, mount, play, expectNoScrollOverflow));

    /// <summary>Attempts to find a registered story by exact identifier (case-insensitive).</summary>
    public bool TryGet(string id, [NotNullWhen(true)] out IMenuStory? story) => byId.TryGetValue(id, out story);

    /// <summary>Returns all stories flagged with <see cref="IMenuStory.IsReferenceGallery"/>.</summary>
    public IMenuStory[] GetReferenceGallery()
    {
        List<IMenuStory> results = [];

        for (var i = 0; i < ordered.Count; i++)
        {
            if (ordered[i].IsReferenceGallery)
                results.Add(ordered[i]);
        }

        return [.. results];
    }

    /// <summary>Matches stories against comma-separated glob patterns such as <c>NewWorld/*,WorldGenerating/*</c> or <c>*</c>.</summary>
    public IMenuStory[] Match(string patterns)
    {
        if (string.IsNullOrWhiteSpace(patterns) || patterns.Trim() == "*")
            return [.. ordered];

        var parts = patterns.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        if (parts.Length == 0)
            return [.. ordered];

        return Match(parts);
    }

    /// <summary>Matches stories against an explicit list of glob patterns (including comma-delimited entries) in registration order.</summary>
    public IMenuStory[] Match(ReadOnlySpan<string> patterns)
    {
        if (patterns.IsEmpty)
            return [.. ordered];

        List<Regex> regexList = [];

        for (var i = 0; i < patterns.Length; i++)
        {
            var entry = patterns[i];

            if (string.IsNullOrWhiteSpace(entry))
                continue;

            var parts = entry.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

            for (var p = 0; p < parts.Length; p++)
            {
                if (parts[p] == "*")
                    return [.. ordered];

                regexList.Add(BuildGlobRegex(parts[p]));
            }
        }

        if (regexList.Count == 0)
            return [.. ordered];

        var regexes = regexList.ToArray();
        List<IMenuStory> matched = [];

        for (var i = 0; i < ordered.Count; i++)
        {
            var story = ordered[i];

            if (MatchesAny(story.Id, regexes))
                matched.Add(story);
        }

        return [.. matched];
    }

    /// <summary>Clears all registered story references so hot-reloaded assemblies can unload cleanly.</summary>
    public void Clear()
    {
        ordered.Clear();
        byId.Clear();
    }

    private static bool MatchesAny(string id, Regex[] regexes)
    {
        for (var i = 0; i < regexes.Length; i++)
        {
            if (regexes[i].IsMatch(id))
                return true;
        }

        return false;
    }

    private static Regex BuildGlobRegex(string pattern)
    {
        var trimmed = pattern.Trim();
        var escaped = Regex.Escape(trimmed).Replace("\\*", ".*").Replace("\\?", ".");
        return new($"^{escaped}$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    }
}
