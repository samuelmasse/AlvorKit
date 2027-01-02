namespace AlvorKit;

/// <summary>Locates visible UI nodes by text or key and formats concise indented UI tree summaries.</summary>
public static class BridgeUiLocator
{
    private const float MinVisibleExtent = 0.5f;
    private const int MaxPathLabelLength = 24;

    /// <summary>Returns whether <paramref name="node"/> is enabled, non-degenerate, and intersects its surface viewport.</summary>
    public static bool IsVisible(BridgeUiSurfaceCapture surface, BridgeUiNodeCapture node)
    {
        if (HasState(node.States, "disabled"))
            return false;

        var hasLogicalArea = node.Rect.Size.X > MinVisibleExtent && node.Rect.Size.Y > MinVisibleExtent;
        var hasScreenArea = node.ScreenRect.Size.X > MinVisibleExtent && node.ScreenRect.Size.Y > MinVisibleExtent;

        if (!hasLogicalArea || !hasScreenArea)
            return false;

        var hitsX = node.ScreenRect.Max.X > surface.Viewport.Min.X && node.ScreenRect.Min.X < surface.Viewport.Max.X;
        var hitsY = node.ScreenRect.Max.Y > surface.Viewport.Min.Y && node.ScreenRect.Min.Y < surface.Viewport.Max.Y;
        return hitsX && hitsY;
    }

    /// <summary>Finds all visible nodes matching <paramref name="text"/>, promoting child labels to interactive ancestors.</summary>
    public static BridgeUiLocatedNode[] FindAllByText(BridgeUiCapture capture, string text, bool exact)
    {
        if (string.IsNullOrWhiteSpace(text))
            return [];

        var needle = text.Trim();
        List<BridgeUiLocatedNode> results = [];

        for (var s = 0; s < capture.Surfaces.Length; s++)
        {
            var surface = capture.Surfaces[s];
            BuildHierarchy(surface, out var parentIndices, out var paths);
            HashSet<int> seenTargets = [];

            for (var i = 0; i < surface.Nodes.Length; i++)
            {
                var node = surface.Nodes[i];

                if (!IsVisible(surface, node) || !MatchesText(node.Text, needle, exact))
                    continue;

                var targetIndex = ResolveInteractiveTarget(surface, parentIndices, i);

                if (!seenTargets.Add(targetIndex))
                    continue;

                var target = surface.Nodes[targetIndex];
                var interactive = IsInteractiveControl(target);
                results.Add(new(s, surface.Name, paths[targetIndex], target, interactive));
            }
        }

        return [.. results];
    }

    /// <summary>Finds the first visible node containing <paramref name="text"/> (case-insensitive substring).</summary>
    public static bool TryFindByText(BridgeUiCapture capture, string text, out BridgeUiLocatedNode match) =>
        TryFindByText(capture, text, false, 0, out match);

    /// <summary>Finds the <paramref name="index"/>-th visible node matching <paramref name="text"/>.</summary>
    public static bool TryFindByText(
        BridgeUiCapture capture,
        string text,
        bool exact,
        int index,
        out BridgeUiLocatedNode match)
    {
        if (index >= 0)
        {
            var all = FindAllByText(capture, text, exact);

            if (index < all.Length)
            {
                match = all[index];
                return true;
            }
        }

        match = default;
        return false;
    }

    /// <summary>Finds the first visible node whose <see cref="BridgeUiNodeCapture.UiKey"/> equals <paramref name="uiKey"/>.</summary>
    public static bool TryFindByKey(BridgeUiCapture capture, string uiKey, out BridgeUiLocatedNode match)
    {
        if (!string.IsNullOrEmpty(uiKey))
        {
            for (var s = 0; s < capture.Surfaces.Length; s++)
            {
                var surface = capture.Surfaces[s];
                BuildHierarchy(surface, out _, out var paths);

                for (var i = 0; i < surface.Nodes.Length; i++)
                {
                    var node = surface.Nodes[i];

                    if (!IsVisible(surface, node) || !string.Equals(node.UiKey, uiKey, StringComparison.Ordinal))
                        continue;

                    match = new(s, surface.Name, paths[i], node, IsInteractiveControl(node));
                    return true;
                }
            }
        }

        match = default;
        return false;
    }

    /// <summary>Formats a concise indented tree listing for all surfaces in <paramref name="capture"/>.</summary>
    public static string FormatTree(BridgeUiCapture capture, bool visibleOnly) =>
        BridgeUiTreeFormatter.Format(capture, visibleOnly);

    /// <summary>Formats a concise indented tree listing for a wire <see cref="BridgeUiSnapshot"/>.</summary>
    public static string FormatTree(BridgeUiSnapshot snapshot, bool visibleOnly) =>
        BridgeUiTreeFormatter.Format(snapshot, visibleOnly);

    /// <summary>Returns whether <paramref name="states"/> contains <paramref name="target"/>.</summary>
    internal static bool HasState(string[] states, string target)
    {
        for (var i = 0; i < states.Length; i++)
        {
            if (states[i].Equals(target, StringComparison.Ordinal))
                return true;
        }

        return false;
    }

    private static void BuildHierarchy(BridgeUiSurfaceCapture surface, out int[] parentIndices, out string[] paths)
    {
        var count = surface.Nodes.Length;
        parentIndices = new int[count];
        paths = new string[count];
        var childCounts = new int[count];
        Dictionary<Ent, int> indexByEnt = [];

        for (var i = 0; i < count; i++)
        {
            var node = surface.Nodes[i];
            indexByEnt[node.Ent] = i;

            if (node.Parent is { } parentEnt && indexByEnt.TryGetValue(parentEnt, out var parentIdx))
            {
                parentIndices[i] = parentIdx;
                var ordinal = childCounts[parentIdx]++;
                var segment = FormatPathSegment(node.Kind, node.Label, node.UiKey, ordinal);
                paths[i] = $"{paths[parentIdx]}/{segment}";
            }
            else
            {
                parentIndices[i] = -1;
                paths[i] = !string.IsNullOrEmpty(node.UiKey) ? node.UiKey : surface.Name;
            }
        }
    }

    private static int ResolveInteractiveTarget(BridgeUiSurfaceCapture surface, int[] parentIndices, int startIndex)
    {
        if (IsInteractiveControl(surface.Nodes[startIndex]))
            return startIndex;

        var parent = parentIndices[startIndex];

        while (parent >= 0)
        {
            var candidate = surface.Nodes[parent];

            if (candidate.Depth == 0 || HasState(candidate.States, "scroll") || !IsVisible(surface, candidate))
                break;

            if (IsInteractiveControl(candidate))
                return parent;

            parent = parentIndices[parent];
        }

        return startIndex;
    }

    private static bool IsInteractiveControl(BridgeUiNodeCapture node) =>
        HasState(node.States, "interactive") && !HasState(node.States, "scroll");

    private static bool MatchesText(string? nodeText, string needle, bool exact)
    {
        if (string.IsNullOrWhiteSpace(nodeText))
            return false;

        return exact
            ? string.Equals(nodeText.Trim(), needle, StringComparison.OrdinalIgnoreCase)
            : nodeText.Contains(needle, StringComparison.OrdinalIgnoreCase);
    }

    private static string FormatPathSegment(string kind, string label, string? uiKey, int ordinal)
    {
        if (!string.IsNullOrEmpty(uiKey))
            return uiKey;

        var sanitized = label.Replace('/', '|').Trim();

        if (sanitized.Length > MaxPathLabelLength)
            sanitized = sanitized[..(MaxPathLabelLength - 1)] + "…";

        return string.IsNullOrEmpty(sanitized) || sanitized.Equals(kind, StringComparison.Ordinal)
            ? $"{kind}[{ordinal}]"
            : $"{kind}({sanitized})[{ordinal}]";
    }
}
