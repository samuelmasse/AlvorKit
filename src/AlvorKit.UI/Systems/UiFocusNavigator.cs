namespace AlvorKit;

/// <summary>Collects active focusables within the frontmost focus scope and resolves Tab and directional steps.</summary>
internal class UiFocusNavigator
{
    private readonly List<EntMut> focusables = [];
    private readonly List<EntMut> focusableScrollOwners = [];
    private readonly List<UiSurface> focusableSurfaces = [];
    private HashSet<EntMut> prevInits = [];
    private HashSet<EntMut> curInits = [];
    private EntMut topScope;
    private EntMut firstScrollable;
    private UiSurface? firstScrollableSurface;
    private bool hasActiveScope;

    /// <summary>Gets the collected active focusable nodes for the current frame.</summary>
    internal List<EntMut> Focusables => focusables;

    /// <summary>Gets the owning UI surface parallel to <see cref="Focusables"/>.</summary>
    internal List<UiSurface> Surfaces => focusableSurfaces;

    /// <summary>Gets the frontmost active focus scope node, or default when none is active.</summary>
    internal EntMut TopScope => topScope;

    /// <summary>Gets whether an active <see cref="IUiFocusComponents.IsFocusScopeFV"/> node constrained collection.</summary>
    internal bool HasActiveScope => hasActiveScope;

    /// <summary>Collects active focusables across surfaces, constraining to the frontmost active focus scope when present.</summary>
    internal void Collect(UiSurfaces surfaces, bool scopesOnly)
    {
        (prevInits, curInits) = (curInits, prevInits);
        focusables.Clear();
        focusableScrollOwners.Clear();
        focusableSurfaces.Clear();
        curInits.Clear();
        firstScrollable = default;
        firstScrollableSurface = null;

        EntMut foundScope = default;
        UiSurface? topScopeSurface = null;

        foreach (var surface in surfaces.Span)
        {
            var active = surfaces.Activate(surface);
            try
            {
                FindTopFocusScope(surface.Root, false, surface, ref foundScope, ref topScopeSurface);
                UiFocusTree.UnselectUnselectables(surface.Root);
            }
            finally
            {
                surfaces.Restore(active);
            }
        }

        topScope = foundScope;
        hasActiveScope = topScope != default && topScopeSurface != null;

        if (hasActiveScope)
        {
            var active = surfaces.Activate(topScopeSurface!);
            try
            {
                CollectFocusables(topScope, false, default, topScopeSurface!);
            }
            finally
            {
                surfaces.Restore(active);
            }

            return;
        }

        if (scopesOnly)
            return;

        foreach (var surface in surfaces.Span)
        {
            var active = surfaces.Activate(surface);
            try
            {
                CollectFocusables(surface.Root, false, default, surface);
            }
            finally
            {
                surfaces.Restore(active);
            }
        }
    }

    /// <summary>Returns the first newly activated initial-focus candidate, or default when none appeared this frame.</summary>
    internal EntMut FindNewInitialFocus()
    {
        foreach (var ent in curInits)
        {
            if (!prevInits.Contains(ent))
                return ent;
        }

        return default;
    }

    /// <summary>Resolves the next or previous Tab focus target, wrapping across collected focusables and respecting focus groups.</summary>
    internal EntMut FindTabTarget(int currentIndex, EntMut focused, int step)
    {
        var count = focusables.Count;

        if (count == 0)
            return default;

        if (count == 1)
            return focusables[0];

        if (currentIndex < 0)
            return step > 0 ? focusables[0] : focusables[count - 1];

        var focusGroup = focused.FocusGroupFV.Resolve();

        for (var offset = 1; offset <= count; offset++)
        {
            var candidate = focusables[(currentIndex + (offset * step) + (count * 2)) % count];
            var nextGroup = candidate.FocusGroupFV.Resolve();

            if (nextGroup != default && nextGroup == focusGroup && offset < count)
                continue;

            if (nextGroup != default)
            {
                var selected = UiFocusTree.FindSelected(nextGroup);

                if (selected != default && focusables.Contains(selected))
                    candidate = selected;
            }

            return candidate;
        }

        return focusables[(currentIndex + step + count) % count];
    }

    /// <summary>Resolves a spatial 2D directional step across collected focusables.</summary>
    internal EntMut FindArrowTarget(int currentIndex, int dirX, int dirY) =>
        UiFocusDirectional.FindTarget(focusables, focusableScrollOwners, currentIndex, dirX, dirY);

    /// <summary>Resolves the active scrollable node for right-stick scrolling (focused ancestor or first scrollable in scope).</summary>
    internal EntMut ResolveScrollTarget(int currentIndex, out UiSurface? surface)
    {
        if ((uint)currentIndex < (uint)focusableScrollOwners.Count)
        {
            var owner = focusableScrollOwners[currentIndex];

            if (owner != default)
            {
                surface = focusableSurfaces[currentIndex];
                return owner;
            }
        }

        surface = firstScrollableSurface;
        return firstScrollable;
    }

    private static void FindTopFocusScope(
        EntMut node,
        bool inputDisabled,
        UiSurface surface,
        ref EntMut topScope,
        ref UiSurface? topScopeSurface)
    {
        if (!UiTree.IsActive(node))
            return;

        inputDisabled |= node.IsInputDisabledFV.Resolve();

        if (inputDisabled)
            return;

        if (node.IsFocusScopeFV.Resolve())
        {
            topScope = node;
            topScopeSurface = surface;
        }

        foreach (var child in node.NodesR.Span)
            FindTopFocusScope(child, inputDisabled, surface, ref topScope, ref topScopeSurface);
    }

    private void CollectFocusables(EntMut node, bool inputDisabled, EntMut scrollOwner, UiSurface surface)
    {
        if (!UiTree.IsActive(node))
            return;

        var isFocusable = node.IsFocusableFV.Resolve();
        inputDisabled |= node.IsInputDisabledFV.Resolve();
        var isScrollable = !inputDisabled && node.IsScrollableFV.Resolve();

        if (isScrollable && firstScrollable == default)
        {
            firstScrollable = node;
            firstScrollableSurface = surface;
        }

        if (isFocusable && !inputDisabled)
        {
            focusables.Add(node);
            focusableScrollOwners.Add(scrollOwner);
            focusableSurfaces.Add(surface);

            if (node.IsInitialFocusFV.Resolve())
                curInits.Add(node);
        }

        var childScrollOwner = isScrollable ? node : scrollOwner;

        foreach (var child in node.NodesR.Span)
            CollectFocusables(child, inputDisabled, childScrollOwner, surface);
    }
}
