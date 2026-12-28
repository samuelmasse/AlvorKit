namespace AlvorKit;

/// <summary>Headless UI controller for building custom or Blend keybinding menus with full <c>Controls.toml</c> coverage.</summary>
public class ControlsMenuState
{
    private readonly InputActions actions;
    private readonly InputPromptFormatter prompts;
    private readonly InputRebindCapture capture;
    private readonly List<string> categories = [];
    private readonly List<InputActionDefinition> visibleActions = [];
    private readonly List<InputConflict> pendingConflicts = [];
    private MenuState state;

    /// <summary>Gets the underlying action coordinator.</summary>
    public InputActions Actions => actions;
    /// <summary>Gets the prompt label formatter.</summary>
    public InputPromptFormatter Prompts => prompts;
    /// <summary>Gets all distinct action categories in registration order.</summary>
    public IReadOnlyList<string> Categories => categories;
    /// <summary>Gets the filtered action definitions matching the active category, search, and modified filters.</summary>
    public IReadOnlyList<InputActionDefinition> VisibleActions => visibleActions;
    /// <summary>Gets conflicts detected by the most recent rebind or catalog assignment.</summary>
    public IReadOnlyList<InputConflict> PendingConflicts => pendingConflicts;
    /// <summary>Gets whether an interactive press-to-bind capture is active.</summary>
    public bool IsCapturing => capture.IsCapturing;
    /// <summary>Gets whether the active capture is appending a sequence step.</summary>
    public bool IsCapturingSequenceStep => capture.IsCapturing && state.PendingSequenceAppend;
    /// <summary>Gets the target action for an active capture or pending conflict.</summary>
    public InputActionId PendingAction => state.PendingAction;
    /// <summary>Gets the target binding slot index (-1 appends a new binding).</summary>
    public int PendingSlot => state.PendingSlot;
    /// <summary>Gets the target composite step index (0..3), or -1 when targeting a whole binding.</summary>
    public int PendingCompositeStep => state.PendingStep;
    /// <summary>Gets whether a candidate binding is paused on a conflict resolution choice.</summary>
    public bool HasPendingConflict => state.PendingBinding != null && pendingConflicts.Count > 0;
    /// <summary>Gets the live capture status label (for example <c>Ctrl+...</c>).</summary>
    public string LiveCaptureLabel => capture.LivePreview;
    /// <summary>Gets the candidate binding awaiting conflict resolution, if any.</summary>
    public InputBinding? PendingBinding => state.PendingBinding;
    /// <summary>Gets a friendly label describing the active OS keyboard layout.</summary>
    public string DetectedKeyboardLayoutLabel => ControlsMenuQueries.DetectKeyboardLayout(actions.Keyboard);

    /// <summary>Gets or sets the active category filter (empty string shows all categories).</summary>
    public string SelectedCategory
    {
        get => state.Category;
        set { state.Category = value ?? string.Empty; Refresh(); }
    }

    /// <summary>Gets or sets the case-insensitive search substring applied to action names, IDs, and binding labels.</summary>
    public string SearchText
    {
        get => state.Search;
        set { state.Search = value ?? string.Empty; Refresh(); }
    }

    /// <summary>Gets or sets whether <see cref="VisibleActions"/> is filtered to modified actions only.</summary>
    public bool OnlyModified
    {
        get => state.OnlyModified;
        set { state.OnlyModified = value; Refresh(); }
    }

    /// <summary>Creates a headless controls menu state bound to <paramref name="actions"/>.</summary>
    public ControlsMenuState(InputActions actions)
    {
        this.actions = actions;
        prompts = new(actions);
        capture = new(actions, prompts);
        state = new() { Category = string.Empty, Search = string.Empty, PendingStep = -1 };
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

            if (state.OnlyModified && !IsActionModified(def.Id))
                continue;

            if (state.Search.Length > 0 && !ControlsMenuQueries.MatchesSearch(prompts, def, state.Search))
                continue;

            visibleActions.Add(def);
        }
    }

    /// <summary>Starts capturing a whole binding for <paramref name="action"/> (<paramref name="slotIndex"/> = -1 appends).</summary>
    public void BeginRebind(InputActionId action, int slotIndex, InputCaptureFilter filter) =>
        StartCapture(action, slotIndex, -1, false, filter);

    /// <summary>Starts capturing one step of a 1D/2D composite (<paramref name="bindingIndex"/> = -1 creates a new composite).</summary>
    public void BeginRebindCompositeStep(InputActionId action, int bindingIndex, int stepIndex, InputCaptureFilter filter) =>
        StartCapture(action, bindingIndex, stepIndex, false, filter & ~InputCaptureFilter.Analog);

    /// <summary>Starts capturing the next step to append to a single or sequence binding.</summary>
    public void BeginSequenceStepCapture(InputActionId action, int bindingIndex, InputCaptureFilter filter) =>
        StartCapture(action, bindingIndex, -1, true, filter & ~InputCaptureFilter.Analog);

    /// <summary>Assigns <paramref name="binding"/> directly (running conflict detection) to a slot or composite step.</summary>
    public void ApplyBindingDirect(InputActionId action, int bindingIndex, int stepIndex, InputBinding binding)
    {
        capture.Cancel();
        ClearPendingConflict();
        state.PendingAction = action;
        state.PendingSlot = bindingIndex;
        state.PendingStep = stepIndex;
        SubmitCandidate(binding);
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

        if (state.PendingSequenceAppend)
        {
            ControlsMenuBindingOps.AppendSequenceStep(actions, state.PendingAction, state.PendingSlot, captured.Primary);
            ClearPendingConflict();
            return;
        }

        SubmitCandidate(captured);
    }

    /// <summary>Resolves a pending conflict by removing conflicting slots/steps and applying the pending binding.</summary>
    public void ResolveReplaceConflicts()
    {
        if (state.PendingBinding == null)
            return;

        ControlsMenuBindingOps.ResolveReplace(
            actions, pendingConflicts, state.PendingAction, state.PendingSlot, state.PendingStep, state.PendingBinding);
        ClearPendingConflict();
    }

    /// <summary>Resolves a pending conflict by swapping the existing slot/step with the first conflicting action.</summary>
    public void ResolveSwapConflict()
    {
        if (state.PendingBinding == null || pendingConflicts.Count == 0)
            return;

        ControlsMenuBindingOps.ResolveSwap(
            actions, pendingConflicts[0], state.PendingAction, state.PendingSlot, state.PendingStep, state.PendingBinding);
        ClearPendingConflict();
    }

    /// <summary>Resolves a pending conflict by keeping both actions bound to the same input.</summary>
    public void ResolveAllowShared()
    {
        if (state.PendingBinding == null)
            return;

        ControlsMenuBindingOps.CommitPending(
            actions, state.PendingAction, state.PendingSlot, state.PendingStep, state.PendingBinding);
        ClearPendingConflict();
    }

    /// <summary>Removes one binding slot from <paramref name="action"/>.</summary>
    public void RemoveBinding(InputActionId action, int slotIndex) =>
        ControlsMenuBindingOps.RemoveBinding(actions, action, slotIndex);

    /// <summary>Clears one step of a 1D/2D composite binding, pruning the composite if all steps become empty.</summary>
    public void ClearCompositeStep(InputActionId action, int bindingIndex, int stepIndex) =>
        ControlsMenuBindingOps.ClearCompositeStep(actions, action, bindingIndex, stepIndex);

    /// <summary>Appends <paramref name="step"/> to a single or sequence binding at <paramref name="bindingIndex"/>.</summary>
    public void AppendSequenceStep(InputActionId action, int bindingIndex, InputStep step) =>
        ControlsMenuBindingOps.AppendSequenceStep(actions, action, bindingIndex, step);

    /// <summary>Removes one step from a sequence binding (demoting to a single binding when one step remains).</summary>
    public void RemoveSequenceStep(InputActionId action, int bindingIndex, int stepIndex) =>
        ControlsMenuBindingOps.RemoveSequenceStep(actions, action, bindingIndex, stepIndex);

    /// <summary>Updates per-binding processor overrides (Scale, Invert, Deadzone, Curve, and Modifiers).</summary>
    public void SetBindingProcessors(InputActionId action, int bindingIndex, InputBindingProcessors processors) =>
        ControlsMenuBindingOps.SetBindingProcessors(actions, action, bindingIndex, processors);

    /// <summary>Gets whether <paramref name="binding"/> is a letter binding supporting <c>Key.*</c> / <c>Char.*</c> toggle.</summary>
    public bool CanTogglePhysicalChar(InputBinding binding) => ControlsMenuQueries.CanTogglePhysicalChar(binding);

    /// <summary>Gets whether <paramref name="binding"/> currently uses printed layout matching (<c>Char.*</c>).</summary>
    public bool IsLayoutCharBinding(InputBinding binding) =>
        binding.Kind == InputBindingKind.Single && binding.Primary.Source == InputSourceKind.LayoutChar;

    /// <summary>Toggles a letter binding between physical (<c>Key.*</c>) and printed (<c>Char.*</c>) matching.</summary>
    public void ToggleBindingPhysicalChar(InputActionId action, int bindingIndex) =>
        ControlsMenuBindingOps.TogglePhysicalChar(actions, action, bindingIndex);

    /// <summary>Gets whether <paramref name="binding"/> is a standalone modifier supporting side selection.</summary>
    public bool CanChangeModifierSide(InputBinding binding) => ControlsMenuQueries.TryGetModifierFamily(binding, out _, out _);

    /// <summary>Gets the active modifier side for a standalone modifier binding.</summary>
    public InputModifierSide GetModifierSide(InputBinding binding) =>
        ControlsMenuQueries.TryGetModifierFamily(binding, out _, out var side) ? side : InputModifierSide.Either;

    /// <summary>Updates whether a standalone modifier binding matches either side, left only, or right only.</summary>
    public void SetBindingModifierSide(InputActionId action, int bindingIndex, InputModifierSide side) =>
        ControlsMenuBindingOps.SetModifierSide(actions, action, bindingIndex, side);

    /// <summary>Updates per-action options (Behavior, Sensitivity, InvertX, InvertY, and HoldMinSeconds).</summary>
    public void SetActionOptions(InputActionId action, InputActionOptions options) => actions.SetActionOptions(action, options);

    /// <summary>Swaps gamepad-only or KBM-only bindings between two actions while preserving the other device.</summary>
    public void SwapBindingsBetweenActions(InputActionId actionA, InputActionId actionB, bool gamepadOnly) =>
        ControlsMenuBindingOps.SwapBindingsBetweenActions(actions, actionA, actionB, gamepadOnly);

    /// <summary>Overrides runtime device routing for one local multiplayer slot.</summary>
    public void SetPlayerRouting(int playerIndex, InputPlayerRouting routing) => actions.OverridePlayerRouting(playerIndex, routing);

    /// <summary>Gets whether <paramref name="action"/> differs from its active preset or factory defaults.</summary>
    public bool IsActionModified(InputActionId action) =>
        actions.TryGetDefinition(action, out var def) && ControlsMenuQueries.IsActionModified(actions, def);

    /// <summary>Gets whether <paramref name="action"/> has non-default options, processors, sequences, or <c>Char.*</c> bindings.</summary>
    public bool HasAdvancedConfig(InputActionId action) =>
        actions.TryGetDefinition(action, out var def) && ControlsMenuQueries.HasAdvancedConfig(def);

    /// <summary>Returns a concise plain-English input shape tag for Layer 2 modals.</summary>
    public string GetActionShapeLabel(InputActionDefinition def) => def.Kind switch
    {
        InputActionKind.Digital => "Button",
        InputActionKind.Axis => "1D Axis",
        _ => def.Options.Vector2Mode == InputVector2Mode.Delta ? "2D Look" : "2D Direction",
    };

    /// <summary>Returns a plain-English label for composite step <paramref name="stepIndex"/> of <paramref name="def"/>.</summary>
    public string GetCompositeStepLabel(InputActionDefinition def, int stepIndex) =>
        def.Kind == InputActionKind.Axis
            ? (stepIndex == 0 ? (def.NegativeLabel ?? "Negative") : (def.PositiveLabel ?? "Positive"))
            : stepIndex switch { 0 => "Up", 1 => "Down", 2 => "Left", _ => "Right" };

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

    /// <summary>Resets every action in <paramref name="category"/> back to preset/factory defaults.</summary>
    public void ResetCategory(string category)
    {
        for (var i = 0; i < actions.Definitions.Count; i++)
        {
            if (actions.Definitions[i].Category.Equals(category, StringComparison.OrdinalIgnoreCase))
                actions.ResetAction(actions.Definitions[i].Id);
        }
    }

    /// <summary>Resets a single action to preset/factory defaults.</summary>
    public void ResetAction(InputActionId action) => actions.ResetAction(action);

    /// <summary>Resets all actions, player routing, and global settings to factory defaults.</summary>
    public void ResetAll() => actions.ResetAll();

    /// <summary>Switches to a named preset.</summary>
    public void SelectPreset(string presetName) => actions.ApplyPreset(presetName);

    private void StartCapture(InputActionId action, int slotIndex, int stepIndex, bool sequenceAppend, InputCaptureFilter filter)
    {
        ClearPendingConflict();
        state.PendingAction = action;
        state.PendingSlot = slotIndex;
        state.PendingStep = stepIndex;
        state.PendingSequenceAppend = sequenceAppend;
        capture.Begin(action, slotIndex, filter);
    }

    private void SubmitCandidate(InputBinding candidate)
    {
        if (state.PendingStep >= 0)
            capture.FindStepConflicts(state.PendingAction, candidate.Primary, pendingConflicts);
        else capture.FindConflicts(state.PendingAction, candidate, pendingConflicts);

        if (pendingConflicts.Count == 0)
        {
            ControlsMenuBindingOps.CommitPending(actions, state.PendingAction, state.PendingSlot, state.PendingStep, candidate);
            ClearPendingConflict();
        }
        else state.PendingBinding = candidate;
    }

    private void ClearPendingConflict()
    {
        state.PendingBinding = null;
        state.PendingStep = -1;
        state.PendingSequenceAppend = false;
        pendingConflicts.Clear();
    }

    private struct MenuState
    {
        public string Category;
        public string Search;
        public bool OnlyModified;
        public InputActionId PendingAction;
        public int PendingSlot;
        public int PendingStep;
        public bool PendingSequenceAppend;
        public InputBinding? PendingBinding;
    }
}
