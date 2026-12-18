namespace AlvorKit;

/// <summary>Headless UI controller for building custom or Blend keybinding menus with zero duplicated capture or conflict logic.</summary>
public class ControlsMenuState
{
    private readonly InputActions actions;
    private readonly InputPromptFormatter prompts;
    private readonly InputRebindCapture capture;
    private readonly List<string> categories = [];
    private readonly List<InputActionDefinition> visibleActions = [];
    private readonly List<InputConflict> pendingConflicts = [];
    private FilterState state;

    /// <summary>Gets the underlying action coordinator.</summary>
    public InputActions Actions => actions;

    /// <summary>Gets the prompt label formatter.</summary>
    public InputPromptFormatter Prompts => prompts;

    /// <summary>Gets all distinct action categories in registration order.</summary>
    public IReadOnlyList<string> Categories => categories;

    /// <summary>Gets the filtered action definitions matching the active category and search query.</summary>
    public IReadOnlyList<InputActionDefinition> VisibleActions => visibleActions;

    /// <summary>Gets conflicts detected by the most recent rebind attempt, awaiting user confirmation.</summary>
    public IReadOnlyList<InputConflict> PendingConflicts => pendingConflicts;

    /// <summary>Gets whether an interactive press-to-bind capture is active.</summary>
    public bool IsCapturing => capture.IsCapturing;

    /// <summary>Gets whether a captured binding is paused on a conflict resolution choice.</summary>
    public bool HasPendingConflict => state.PendingBinding != null && pendingConflicts.Count > 0;

    /// <summary>Gets the live capture status label (for example <c>Ctrl+...</c>).</summary>
    public string LiveCaptureLabel => capture.LivePreview;

    /// <summary>Gets the candidate binding awaiting conflict resolution, if any.</summary>
    public InputBinding? PendingBinding => state.PendingBinding;

    /// <summary>Gets or sets the active category filter (empty string shows all categories).</summary>
    public string SelectedCategory
    {
        get => state.Category;
        set { state.Category = value ?? string.Empty; Refresh(); }
    }

    /// <summary>Gets or sets the case-insensitive search substring applied to action names and labels.</summary>
    public string SearchText
    {
        get => state.Search;
        set { state.Search = value ?? string.Empty; Refresh(); }
    }

    /// <summary>Creates a headless controls menu state bound to <paramref name="actions"/>.</summary>
    public ControlsMenuState(InputActions actions)
    {
        this.actions = actions;
        prompts = new(actions);
        capture = new(actions, prompts);
        state = new() { Category = string.Empty, Search = string.Empty };
        Refresh();
    }

    /// <summary>Rebuilds the category list and filtered visible action rows from <see cref="InputActions.Definitions"/>.</summary>
    public void Refresh()
    {
        categories.Clear();
        visibleActions.Clear();
        var definitions = actions.Definitions;

        for (var i = 0; i < definitions.Count; i++)
        {
            var def = definitions[i];

            if (!categories.Contains(def.Category))
                categories.Add(def.Category);

            if (state.Category.Length > 0 && !def.Category.Equals(state.Category, StringComparison.OrdinalIgnoreCase))
                continue;

            if (state.Search.Length > 0
                && !def.DisplayName.Contains(state.Search, StringComparison.OrdinalIgnoreCase)
                && !def.Id.FullName.Contains(state.Search, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            visibleActions.Add(def);
        }
    }

    /// <summary>Starts capturing a new binding for <paramref name="action"/> (<paramref name="slotIndex"/> = -1 appends).</summary>
    public void BeginRebind(InputActionId action, int slotIndex, InputCaptureFilter filter)
    {
        ClearPendingConflict();
        state.PendingAction = action;
        state.PendingSlot = slotIndex;
        capture.Begin(action, slotIndex, filter);
    }

    /// <summary>Cancels any active capture or pending conflict prompt.</summary>
    public void CancelRebind()
    {
        capture.Cancel();
        ClearPendingConflict();
    }

    /// <summary>Advances live press-to-bind capture once per frame; commits immediately if no conflict exists.</summary>
    public void Update()
    {
        if (!capture.IsCapturing)
            return;

        var captured = capture.Poll(out var cancelled);

        if (cancelled || captured == null)
            return;

        capture.FindConflicts(state.PendingAction, captured, pendingConflicts);

        if (pendingConflicts.Count == 0)
            CommitBinding(state.PendingAction, state.PendingSlot, captured);
        else state.PendingBinding = captured;
    }

    /// <summary>Resolves a pending conflict by unbinding conflicting slots and applying the new binding.</summary>
    public void ResolveReplaceConflicts()
    {
        if (state.PendingBinding == null)
            return;

        for (var i = 0; i < pendingConflicts.Count; i++)
            RemoveBinding(pendingConflicts[i].ActionId, pendingConflicts[i].SlotIndex);

        CommitBinding(state.PendingAction, state.PendingSlot, state.PendingBinding);
        ClearPendingConflict();
    }

    /// <summary>Resolves a pending conflict by swapping the existing slot's binding with the first conflicting action.</summary>
    public void ResolveSwapConflict()
    {
        if (state.PendingBinding == null || pendingConflicts.Count == 0)
            return;

        InputBinding? previous = null;

        if (actions.TryGetDefinition(state.PendingAction, out var targetDef)
            && state.PendingSlot >= 0 && state.PendingSlot < targetDef.Bindings.Length)
        {
            previous = targetDef.Bindings[state.PendingSlot];
        }

        var conflict = pendingConflicts[0];

        if (previous != null)
            CommitBinding(conflict.ActionId, conflict.SlotIndex, previous);
        else RemoveBinding(conflict.ActionId, conflict.SlotIndex);

        CommitBinding(state.PendingAction, state.PendingSlot, state.PendingBinding);
        ClearPendingConflict();
    }

    /// <summary>Resolves a pending conflict by keeping both actions bound to the same input.</summary>
    public void ResolveAllowShared()
    {
        if (state.PendingBinding == null)
            return;

        CommitBinding(state.PendingAction, state.PendingSlot, state.PendingBinding);
        ClearPendingConflict();
    }

    /// <summary>Removes one binding slot from <paramref name="action"/>.</summary>
    public void RemoveBinding(InputActionId action, int slotIndex)
    {
        if (!actions.TryGetDefinition(action, out var def))
            return;

        var current = def.Bindings;

        if ((uint)slotIndex >= (uint)current.Length)
            return;

        var updated = new List<InputBinding>(current.Length - 1);

        for (var i = 0; i < current.Length; i++)
        {
            if (i != slotIndex)
                updated.Add(current[i]);
        }

        actions.SetBindings(action, CollectionsMarshal.AsSpan(updated));
    }

    /// <summary>Clears all bindings on <paramref name="action"/> (explicitly unbound) when allowed.</summary>
    public void ClearBindings(InputActionId action)
    {
        if (actions.TryGetDefinition(action, out var def) && def.Options.AllowUnbind)
            actions.SetBindings(action);
    }

    /// <summary>Toggles Hold vs Toggle behavior for a digital action.</summary>
    public void ToggleBehavior(InputActionId action)
    {
        if (!actions.TryGetDefinition(action, out var def) || def.Kind != InputActionKind.Digital)
            return;

        var next = def.Options.Behavior == InputBehaviorMode.Hold ? InputBehaviorMode.Toggle : InputBehaviorMode.Hold;
        actions.SetActionOptions(action, def.Options with { Behavior = next });
    }

    /// <summary>Resets every visible action in the current category back to preset/factory defaults.</summary>
    public void ResetCategory(string category)
    {
        var definitions = actions.Definitions;

        for (var i = 0; i < definitions.Count; i++)
        {
            if (definitions[i].Category.Equals(category, StringComparison.OrdinalIgnoreCase))
                actions.ResetAction(definitions[i].Id);
        }
    }

    /// <summary>Resets a single action to preset/factory defaults.</summary>
    public void ResetAction(InputActionId action) => actions.ResetAction(action);

    /// <summary>Resets all actions and settings to factory defaults.</summary>
    public void ResetAll() => actions.ResetAll();

    /// <summary>Switches to a named preset.</summary>
    public void SelectPreset(string presetName) => actions.ApplyPreset(presetName);

    private void CommitBinding(InputActionId action, int slotIndex, InputBinding binding)
    {
        if (!actions.TryGetDefinition(action, out var def))
            return;

        var list = new List<InputBinding>(def.Bindings.Length + 1);

        for (var i = 0; i < def.Bindings.Length; i++)
            list.Add(def.Bindings[i]);

        if (slotIndex >= 0 && slotIndex < list.Count)
            list[slotIndex] = binding;
        else if (!list.Contains(binding))
            list.Add(binding);

        actions.SetBindings(action, CollectionsMarshal.AsSpan(list));
    }

    private void ClearPendingConflict()
    {
        state.PendingBinding = null;
        pendingConflicts.Clear();
    }

    private struct FilterState
    {
        public string Category;
        public string Search;
        public InputActionId PendingAction;
        public int PendingSlot;
        public InputBinding? PendingBinding;
    }
}
