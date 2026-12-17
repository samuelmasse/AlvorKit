namespace AlvorKit;

/// <summary>Tracks keyboard focus and dispatches navigation across the active UI surfaces.</summary>
public class UiFocus(Keyboard keyboard)
{
    private readonly List<EntMut> focusables = [];
    private readonly List<UiSurface> focusableSurfaces = [];
    private HashSet<EntMut> inits = [];
    private HashSet<EntMut> newInits = [];
    private EntMut focused;
    private EntMut textEditNode;
    private bool tabMode;

    /// <summary>Gets the currently focused UI node, or default when nothing has keyboard focus.</summary>
    public EntMut Focused => focused;

    /// <summary>Gets whether an active focused UI control is currently capturing text input.</summary>
    public bool IsEditingText => textEditNode != default && UiTree.IsActive(textEditNode) && textEditNode.IsFocusedR;

    /// <summary>Marks <paramref name="ent"/> as actively capturing text input, or clears its text-edit claim.</summary>
    public void SetTextEditing(EntMut ent, bool active)
    {
        if (active)
            textEditNode = ent;
        else if (textEditNode == ent)
            textEditNode = default;
    }

    public void Focus(EntMut ent, bool tab)
    {
        if (ent != default && !UiTree.IsActive(ent))
            return;

        tabMode = tab;

        var defer = ent.DeferFocusFV.Resolve();
        if (defer != default && DeferFocus(defer))
            return;

        focused.IsFocusedR = false;
        ent.IsFocusedR = true;
        focused = ent;

        if (textEditNode != ent)
            textEditNode = default;

        var focusGroup = ent.FocusGroupFV.Resolve();
        if (focusGroup != default)
        {
            RemoveSelect(focusGroup);
            focusGroup.SelectedR = ent;
        }
        else RemoveSelect(ent);

        ent.IsSelectedR = true;
        if (UiTree.IsActive(ent))
            ent.OnFocusFV.Resolve()?.Invoke();
    }

    private bool DeferFocus(EntMut ent)
    {
        if (!UiTree.IsActive(ent))
            return false;

        if (ent == focused)
            return true;

        foreach (var c in ent.NodesR.Span)
        {
            if (DeferFocus(c))
                return true;
        }

        return false;
    }

    private void RemoveSelect(EntMut ent)
    {
        if (!UiTree.IsActive(ent))
            return;

        if (ent.IsSelectedR)
        {
            ent.IsSelectedR = false;
            ent.OnUnselectFV.Resolve()?.Invoke();
        }

        foreach (var c in ent.NodesR.Span)
            RemoveSelect(c);
    }

    internal void Update(UiSurfaces surfaces)
    {
        (inits, newInits) = (newInits, inits);
        focusables.Clear();
        focusableSurfaces.Clear();
        newInits.Clear();
        foreach (var surface in surfaces.Span)
        {
            var active = surfaces.Activate(surface);
            try
            {
                CollectFocusables(surface.Root, false, surface);
                UnselectUnselectables(surface.Root);
            }
            finally
            {
                surfaces.Restore(active);
            }
        }

        int index = focusables.IndexOf(focused);
        if (index < 0)
        {
            EntMut target = default;

            foreach (var ent in newInits)
            {
                if (!inits.Contains(ent))
                {
                    target = ent;
                    break;
                }
            }

            if (target == default && tabMode && focusables.Count > 0)
                target = focusables[0];

            Focus(target, tabMode, surfaces);
        }

        var focusGroup = focused.FocusGroupFV.Resolve();

        if (focusables.Count > 0 && keyboard.IsKeyPressedRepeated(Keys.Tab))
        {
            int offset = 1;

            while (offset < focusables.Count)
            {
                var focusable = focusables[(index + offset) % focusables.Count];
                var nextFocuseGroup = focusable.FocusGroupFV.Resolve();

                if (nextFocuseGroup == default || nextFocuseGroup != focusGroup)
                    break;

                offset++;
            }

            if (offset < focusables.Count)
            {
                var focusable = focusables[(index + offset) % focusables.Count];
                var nextFocuseGroup = focusable.FocusGroupFV.Resolve();

                if (nextFocuseGroup != default)
                {
                    var selected = FindSelected(nextFocuseGroup);
                    if (selected != default)
                        focusable = selected;
                }

                Focus(focusable, true, surfaces);
            }
        }
    }

    private void Focus(
        EntMut ent,
        bool tab,
        UiSurfaces surfaces)
    {
        UiSurface? surface = null;
        if (ent != default)
        {
            var index = focusables.IndexOf(ent);
            if (index >= 0)
                surface = focusableSurfaces[index];
        }
        if (surface is null)
        {
            Focus(ent, tab);
            return;
        }

        var active = surfaces.Activate(surface);
        try
        {
            Focus(ent, tab);
        }
        finally
        {
            surfaces.Restore(active);
        }
    }

    private void CollectFocusables(
        EntMut n,
        bool inputDisabled,
        UiSurface surface)
    {
        if (!UiTree.IsActive(n))
            return;

        var isFocusable = n.IsFocusableFV.Resolve();
        inputDisabled |= n.IsInputDisabledFV.Resolve();

        if (isFocusable && !inputDisabled)
        {
            focusables.Add(n);
            focusableSurfaces.Add(surface);

            if (n.IsInitialFocusFV.Resolve())
                newInits.Add(n);
        }

        foreach (var c in n.NodesR.Span)
            CollectFocusables(c, inputDisabled, surface);
    }

    private void UnselectUnselectables(EntMut n)
    {
        if (!UiTree.IsActive(n))
            return;

        if (n.SelectedR != default)
        {
            var selected = n.SelectedR;
            if (!HasChild(n, selected))
            {
                selected.IsSelectedR = false;
                if (UiTree.IsActive(selected))
                    selected.OnUnselectFV.Resolve()?.Invoke();
                n.SelectedR = default;
            }
        }

        foreach (var c in n.NodesR.Span)
            UnselectUnselectables(c);
    }

    private bool HasChild(EntMut n, EntMut child)
    {
        if (!UiTree.IsActive(n))
            return false;

        if (n == child)
            return true;

        foreach (var c in n.NodesR.Span)
        {
            if (HasChild(c, child))
                return true;
        }

        return false;
    }

    private EntMut FindSelected(EntMut ent)
    {
        if (!UiTree.IsActive(ent))
            return default;

        if (ent.IsSelectedR)
            return ent;

        foreach (var c in ent.NodesR.Span)
        {
            var selected = FindSelected(c);
            if (selected != default)
                return selected;
        }

        return default;
    }
}
