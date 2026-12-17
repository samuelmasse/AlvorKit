namespace AlvorKit;

/// <summary>Tracks keyboard focus and dispatches Tab, directional, and Enter activation across active UI surfaces.</summary>
public class UiFocus(Keyboard keyboard)
{
    private readonly UiFocusNavigator navigator = new();
    private EntMut focused;
    private EntMut textEditNode;
    private EntMut lastScope;
    private bool keyboardNav;
    private bool navigateScopesOnly;
    private bool navigationSuppressed;

    /// <summary>Gets the currently focused UI node, or default when nothing has keyboard focus.</summary>
    public EntMut Focused => focused;

    /// <summary>Gets whether the UI is currently in keyboard navigation mode rather than pointer mode.</summary>
    public bool IsKeyboardNavigation => keyboardNav;

    /// <summary>Gets whether an active focused UI control is currently capturing text input.</summary>
    public bool IsEditingText => textEditNode != default && UiTree.IsActive(textEditNode) && textEditNode.IsFocusedR;

    /// <summary>Gets whether an active modal or menu focus scope currently constrains keyboard navigation.</summary>
    public bool HasActiveFocusScope => navigator.HasActiveScope;

    /// <summary>Gets or sets whether keyboard navigation only collects controls inside active focus scopes.</summary>
    public bool NavigateScopesOnly
    {
        get => navigateScopesOnly;
        set => navigateScopesOnly = value;
    }

    /// <summary>Gets whether keyboard focus traversal and activation are temporarily suppressed.</summary>
    public bool IsNavigationSuppressed => navigationSuppressed;

    /// <summary>Returns whether <paramref name="ent"/> should render a keyboard navigation highlight.</summary>
    public bool IsKeyboardFocused(EntMut ent) => keyboardNav && ent != default && ent == focused;

    /// <summary>Marks <paramref name="ent"/> as actively capturing text input, or clears its text-edit claim.</summary>
    public void SetTextEditing(EntMut ent, bool active)
    {
        if (active)
            textEditNode = ent;
        else if (textEditNode == ent)
            textEditNode = default;
    }

    /// <summary>Suppresses or resumes keyboard focus traversal and activation (for modal inline text editors).</summary>
    public void SetNavigationSuppressed(bool suppressed) => navigationSuppressed = suppressed;

    /// <summary>Enables or disables keyboard navigation mode so newly opened menus gain initial focus automatically.</summary>
    public void SetKeyboardMode(bool active)
    {
        if (active)
            keyboardNav = true;
        else ClearKeyboardNavigation();
    }

    /// <summary>Leaves keyboard navigation mode and clears non-text focus so pointer mode shows no sticky highlight.</summary>
    public void ClearKeyboardNavigation()
    {
        keyboardNav = false;

        if (focused != default && !IsEditingText)
            ClearFocusedNode();
    }

    /// <summary>Moves focus to <paramref name="ent"/> and updates keyboard navigation mode when focusing a node.</summary>
    public void Focus(EntMut ent, bool keyboard)
    {
        if (ent == default)
        {
            ClearFocusedNode();
            return;
        }

        if (!UiTree.IsActive(ent))
            return;

        keyboardNav = keyboard;

        var defer = ent.DeferFocusFV.Resolve();

        if (defer != default && UiFocusTree.Contains(defer, focused))
            return;

        focused.IsFocusedR = false;
        ent.IsFocusedR = true;
        focused = ent;

        if (textEditNode != ent)
            textEditNode = default;

        var focusGroup = ent.FocusGroupFV.Resolve();

        if (focusGroup != default)
        {
            UiFocusTree.RemoveSelect(focusGroup);
            focusGroup.SelectedR = ent;
        }
        else UiFocusTree.RemoveSelect(ent);

        ent.IsSelectedR = true;

        if (UiTree.IsActive(ent))
            ent.OnFocusFV.Resolve()?.Invoke();
    }

    internal void SyncScopeFocus(UiSurfaces surfaces)
    {
        navigator.Collect(surfaces, navigateScopesOnly);
        var scopeChanged = navigator.TopScope != lastScope;
        lastScope = navigator.TopScope;
        var focusables = navigator.Focusables;

        if (focusables.IndexOf(focused) < 0)
            ReconcileMissingFocus(surfaces, focusables, scopeChanged);
    }

    internal void Update(UiSurfaces surfaces)
    {
        navigator.Collect(surfaces, navigateScopesOnly);
        var scopeChanged = navigator.TopScope != lastScope;
        lastScope = navigator.TopScope;
        var focusables = navigator.Focusables;
        var index = focusables.IndexOf(focused);

        if (index < 0)
            index = ReconcileMissingFocus(surfaces, focusables, scopeChanged);

        if (navigationSuppressed || focusables.Count == 0)
            return;

        if (keyboard.IsKeyPressedRepeated(Keys.Tab))
        {
            var step = IsShiftDown() ? -1 : 1;
            var target = navigator.FindTabTarget(index, focused, step);

            if (target != default)
                Focus(target, true, surfaces);

            return;
        }

        if (!navigator.HasActiveScope)
            return;

        if (keyboardNav && !IsEditingText && focused != default && index >= 0
            && (keyboard.IsKeyPressed(Keys.Enter) || keyboard.IsKeyPressed(Keys.KeypadEnter)))
        {
            focused.OnClickFV.Resolve()?.Invoke();
            return;
        }

        HandleArrowNavigation(surfaces, index);
    }

    private int ReconcileMissingFocus(UiSurfaces surfaces, List<EntMut> focusables, bool scopeChanged)
    {
        if (focused != default && !keyboardNav && !navigator.HasActiveScope && IsLiveFocusable(focused))
            return -1;

        var target = navigator.FindNewInitialFocus();

        if (target == default && keyboardNav && focusables.Count > 0 && (scopeChanged || focused != default))
            target = focusables[0];

        if (target != default)
            Focus(target, keyboardNav, surfaces);
        else ClearFocusedNode();

        return focusables.IndexOf(focused);
    }

    private void ClearFocusedNode()
    {
        focused.IsFocusedR = false;
        focused = default;
        textEditNode = default;
    }

    private void HandleArrowNavigation(UiSurfaces surfaces, int index)
    {
        if (keyboard.IsKeyDown(Keys.LeftControl) || keyboard.IsKeyDown(Keys.RightControl))
            return;

        var dirX = 0;
        var dirY = 0;

        if (keyboard.IsKeyPressedRepeated(Keys.Up))
            dirY = -1;
        else if (keyboard.IsKeyPressedRepeated(Keys.Down))
            dirY = 1;
        else if (!IsEditingText && keyboard.IsKeyPressedRepeated(Keys.Left))
            dirX = -1;
        else if (!IsEditingText && keyboard.IsKeyPressedRepeated(Keys.Right))
            dirX = 1;
        else return;

        var target = navigator.FindArrowTarget(index, dirX, dirY);

        if (target != default)
            Focus(target, true, surfaces);
    }

    private void Focus(EntMut ent, bool keyboard, UiSurfaces surfaces)
    {
        UiSurface? surface = null;

        if (ent != default)
        {
            var index = navigator.Focusables.IndexOf(ent);

            if (index >= 0)
                surface = navigator.Surfaces[index];
        }

        if (surface is null)
        {
            Focus(ent, keyboard);
            return;
        }

        var active = surfaces.Activate(surface);
        try { Focus(ent, keyboard); }
        finally { surfaces.Restore(active); }
    }

    private bool IsShiftDown() =>
        keyboard.IsKeyDown(Keys.LeftShift) || keyboard.IsKeyDown(Keys.RightShift);

    private static bool IsLiveFocusable(EntMut ent) =>
        UiTree.IsActive(ent) && !ent.IsInputDisabledFV.Resolve();
}
