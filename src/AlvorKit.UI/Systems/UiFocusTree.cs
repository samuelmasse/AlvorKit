namespace AlvorKit;

/// <summary>Tree traversal helpers for focus deferral and selection bookkeeping in <see cref="UiFocus"/>.</summary>
internal static class UiFocusTree
{
    /// <summary>Returns whether <paramref name="target"/> already lies inside the active subtree rooted at <paramref name="node"/>.</summary>
    internal static bool Contains(EntMut node, EntMut target)
    {
        if (!UiTree.IsActive(node))
            return false;

        if (node == target)
            return true;

        foreach (var child in node.NodesR.Span)
        {
            if (Contains(child, target))
                return true;
        }

        return false;
    }

    /// <summary>Finds the first active node marked <see cref="IUiFocusComponents.IsSelectedR"/> in <paramref name="node"/>.</summary>
    internal static EntMut FindSelected(EntMut node)
    {
        if (!UiTree.IsActive(node))
            return default;

        if (node.IsSelectedR)
            return node;

        foreach (var child in node.NodesR.Span)
        {
            var selected = FindSelected(child);

            if (selected != default)
                return selected;
        }

        return default;
    }

    /// <summary>Clears <see cref="IUiFocusComponents.IsSelectedR"/> across <paramref name="node"/> and its descendants.</summary>
    internal static void RemoveSelect(EntMut node)
    {
        if (!UiTree.IsActive(node))
            return;

        if (node.IsSelectedR)
        {
            node.IsSelectedR = false;
            node.OnUnselectFV.Resolve()?.Invoke();
        }

        foreach (var child in node.NodesR.Span)
            RemoveSelect(child);
    }

    /// <summary>Clears stale <see cref="IUiFocusComponents.SelectedR"/> references that are no longer descendants.</summary>
    internal static void UnselectUnselectables(EntMut node)
    {
        if (!UiTree.IsActive(node))
            return;

        if (node.SelectedR != default)
        {
            var selected = node.SelectedR;

            if (!Contains(node, selected))
            {
                selected.IsSelectedR = false;

                if (UiTree.IsActive(selected))
                    selected.OnUnselectFV.Resolve()?.Invoke();

                node.SelectedR = default;
            }
        }

        foreach (var child in node.NodesR.Span)
            UnselectUnselectables(child);
    }
}
