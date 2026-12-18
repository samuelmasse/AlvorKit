namespace AlvorKit;

/// <summary>Tracks keyboard and gamepad focus, leases UI/TextEntry contexts, and dispatches directional and confirm navigation.</summary>
public class UiFocus(Keyboard keyboard, InputActions actions, UiInputMap uiInput) : IDisposable
{
    private const double RightStickScrollStepsPerSecond = 16.5;

    private readonly UiFocusNavigator navigator = new();
    private FocusState state;

    /// <summary>Gets the currently focused UI node, or default when nothing has keyboard or gamepad focus.</summary>
    public EntMut Focused => state.Focused;

    /// <summary>Gets whether the UI is currently in keyboard/gamepad navigation mode rather than pointer mode.</summary>
    public bool IsKeyboardNavigation => state.KeyboardNav;

    /// <summary>Gets whether an active focused UI control is currently capturing text input.</summary>
    public bool IsEditingText => state.TextEditNode != default && UiTree.IsActive(state.TextEditNode) && state.TextEditNode.IsFocusedR;

    /// <summary>Gets whether an active modal or menu focus scope currently constrains navigation.</summary>
    public bool HasActiveFocusScope => navigator.HasActiveScope;

    /// <summary>Gets or sets whether focus traversal only collects controls inside active focus scopes.</summary>
    public bool NavigateScopesOnly
    {
        get => state.NavigateScopesOnly;
        set => state.NavigateScopesOnly = value;
    }

    /// <summary>Gets whether focus traversal and activation are temporarily suppressed.</summary>
    public bool IsNavigationSuppressed => state.ManualSuppression || state.SuppressionDepth > 0;

    /// <summary>Returns whether <paramref name="ent"/> should render a keyboard/gamepad navigation highlight.</summary>
    public bool IsKeyboardFocused(EntMut ent) => state.KeyboardNav && ent != default && ent == state.Focused;

    /// <summary>Marks <paramref name="ent"/> as actively capturing text input and leases <see cref="InputActions.TextEntryContext"/>.</summary>
    public void SetTextEditing(EntMut ent, bool active)
    {
        if (active)
            state.TextEditNode = ent;
        else if (state.TextEditNode == ent)
            state.TextEditNode = default;

        SyncTextEntryLease();
    }

    /// <summary>Suppresses or resumes focus traversal and activation manually.</summary>
    public void SetNavigationSuppressed(bool suppressed) => state.ManualSuppression = suppressed;

    /// <summary>Increments nested focus-navigation suppression (used by open dropdowns and overlays).</summary>
    public void PushNavigationSuppression() => state.SuppressionDepth++;

    /// <summary>Decrements nested focus-navigation suppression.</summary>
    public void PopNavigationSuppression()
    {
        if (state.SuppressionDepth > 0)
            state.SuppressionDepth--;
    }

    /// <summary>Enables or disables keyboard/gamepad navigation mode so newly opened menus gain initial focus automatically.</summary>
    public void SetKeyboardMode(bool active)
    {
        if (active)
            state.KeyboardNav = true;
        else ClearKeyboardNavigation();
    }

    /// <summary>Leaves navigation mode and clears non-text focus so pointer mode shows no sticky highlight.</summary>
    public void ClearKeyboardNavigation()
    {
        state.KeyboardNav = false;

        if (state.Focused != default && !IsEditingText)
            ClearFocusedNode();
    }

    /// <summary>Moves focus to <paramref name="ent"/> and updates navigation mode when focusing a node.</summary>
    public void Focus(EntMut ent, bool keyboardNavigation)
    {
        if (ent == default)
        {
            ClearFocusedNode();
            return;
        }

        if (!UiTree.IsActive(ent))
            return;

        state.KeyboardNav = keyboardNavigation;
        var defer = ent.DeferFocusFV.Resolve();

        if (defer != default && UiFocusTree.Contains(defer, state.Focused))
            return;

        state.Focused.IsFocusedR = false;
        ent.IsFocusedR = true;
        state.Focused = ent;

        if (state.TextEditNode != ent)
        {
            state.TextEditNode = default;
            SyncTextEntryLease();
        }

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

    /// <summary>Releases any active UI or text-entry context leases held by this focus controller.</summary>
    public void Dispose()
    {
        state.ScopeLease.Dispose();
        state.TextEntryLease.Dispose();
    }

    internal void SyncScopeFocus(UiSurfaces surfaces)
    {
        navigator.Collect(surfaces, state.NavigateScopesOnly);
        SyncScopeLease();
        SyncTextEntryLease();
        var scopeChanged = navigator.TopScope != state.LastScope;
        state.LastScope = navigator.TopScope;
        var focusables = navigator.Focusables;

        if (focusables.IndexOf(state.Focused) < 0)
            ReconcileMissingFocus(surfaces, focusables, scopeChanged);
    }

    internal void Update(UiSurfaces surfaces, double delta)
    {
        navigator.Collect(surfaces, state.NavigateScopesOnly);
        SyncScopeLease();
        SyncTextEntryLease();
        var scopeChanged = navigator.TopScope != state.LastScope;
        state.LastScope = navigator.TopScope;
        var focusables = navigator.Focusables;
        var index = focusables.IndexOf(state.Focused);

        if (index < 0)
            index = ReconcileMissingFocus(surfaces, focusables, scopeChanged);

        if (IsNavigationSuppressed || focusables.Count == 0 || actions.RebindCaptureContext.IsActive)
            return;

        if (TryHandleTabNavigation(surfaces, index))
            return;

        if (!navigator.HasActiveScope)
            return;

        HandleRightStickScroll(surfaces, index, delta);

        if (state.KeyboardNav && !IsEditingText && state.Focused != default && index >= 0 && uiInput.Confirm.WasPressed)
        {
            var action = state.Focused.OnClickFV.Resolve() ?? state.Focused.OnPressFV.Resolve();

            if (action != null)
            {
                uiInput.Confirm.Consume();
                action();
                return;
            }
        }

        HandleDirectionalNavigation(surfaces, index);
    }

    private bool TryHandleTabNavigation(UiSurfaces surfaces, int index)
    {
        var step = 0;

        if (uiInput.Context.IsActive)
        {
            if (uiInput.PrevFocus.WasRepeated)
                step = -1;
            else if (uiInput.NextFocus.WasRepeated)
                step = 1;
        }
        else if (!IsEditingText && keyboard.IsKeyPressedRepeated(Keys.Tab))
        {
            step = keyboard.IsKeyDown(Keys.LeftShift) || keyboard.IsKeyDown(Keys.RightShift) ? -1 : 1;
        }

        if (step == 0)
            return false;

        var target = navigator.FindTabTarget(index, state.Focused, step);

        if (target != default)
            Focus(target, true, surfaces);

        return true;
    }

    private void HandleRightStickScroll(UiSurfaces surfaces, int index, double delta)
    {
        if (IsEditingText || delta <= 0)
            return;

        var stick = uiInput.Scroll.Value;

        if (stick == Vec2.Zero)
            return;

        var target = navigator.ResolveScrollTarget(index, out var surface);

        if (target == default || surface == null)
            return;

        var active = surfaces.Activate(surface);
        try
        {
            var onScroll = target.OnScrollFV.Resolve();

            if (onScroll != null)
            {
                var scale = (float)(delta * RightStickScrollStepsPerSecond);
                onScroll(new(-stick.X * scale, -stick.Y * scale));
            }
        }
        finally
        {
            surfaces.Restore(active);
        }
    }

    private void HandleDirectionalNavigation(UiSurfaces surfaces, int index)
    {
        if (IsEditingText)
            return;

        var step = uiInput.Navigate.DigitalStep;
        var dirX = 0;
        var dirY = 0;

        if (step.Y != 0)
            dirY = step.Y;
        else if (step.X != 0)
            dirX = step.X;
        else return;

        var target = navigator.FindArrowTarget(index, dirX, dirY);

        if (target != default)
            Focus(target, true, surfaces);
    }

    private int ReconcileMissingFocus(UiSurfaces surfaces, List<EntMut> focusables, bool scopeChanged)
    {
        if (state.Focused != default && !state.KeyboardNav && !navigator.HasActiveScope && IsLiveFocusable(state.Focused))
            return -1;

        var target = navigator.FindNewInitialFocus();

        if (target == default && state.KeyboardNav && focusables.Count > 0 && (scopeChanged || state.Focused != default))
            target = focusables[0];

        if (target != default)
            Focus(target, state.KeyboardNav, surfaces);
        else ClearFocusedNode();

        return focusables.IndexOf(state.Focused);
    }

    private void ClearFocusedNode()
    {
        state.Focused.IsFocusedR = false;
        state.Focused = default;
        state.TextEditNode = default;
        SyncTextEntryLease();
    }

    private void SyncScopeLease()
    {
        if (navigator.HasActiveScope)
        {
            if (!state.ScopeLease.IsActive)
                state.ScopeLease = uiInput.Context.Acquire();
        }
        else if (state.ScopeLease.IsActive)
        {
            state.ScopeLease.Dispose();
        }
    }

    private void SyncTextEntryLease()
    {
        if (IsEditingText)
        {
            if (!state.TextEntryLease.IsActive)
                state.TextEntryLease = actions.TextEntryContext.Acquire();
        }
        else if (state.TextEntryLease.IsActive)
        {
            state.TextEntryLease.Dispose();
        }
    }

    private void Focus(EntMut ent, bool keyboardNavigation, UiSurfaces surfaces)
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
            Focus(ent, keyboardNavigation);
            return;
        }

        var active = surfaces.Activate(surface);
        try { Focus(ent, keyboardNavigation); }
        finally { surfaces.Restore(active); }
    }

    private static bool IsLiveFocusable(EntMut ent) =>
        UiTree.IsActive(ent) && !ent.IsInputDisabledFV.Resolve();

    private struct FocusState
    {
        public EntMut Focused;
        public EntMut TextEditNode;
        public EntMut LastScope;
        public InputContextLease ScopeLease;
        public InputContextLease TextEntryLease;
        public int SuppressionDepth;
        public bool KeyboardNav;
        public bool NavigateScopesOnly;
        public bool ManualSuppression;
    }
}
