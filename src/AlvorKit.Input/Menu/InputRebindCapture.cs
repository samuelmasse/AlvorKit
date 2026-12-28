namespace AlvorKit;

/// <summary>Interactive press-to-bind capture controller supporting modifiers, chords, mouse, gamepads, and raw joysticks.</summary>
public class InputRebindCapture(InputActions actions, InputPromptFormatter prompts)
{
    private readonly InputRebindGamepadPoller gamepadPoller = new(actions, prompts);
    private CaptureState state;

    /// <summary>Gets whether interactive capture is currently listening for hardware input.</summary>
    public bool IsCapturing => state.Active;

    /// <summary>Gets the action currently being rebound, if any.</summary>
    public InputActionId TargetAction => state.TargetAction;

    /// <summary>Gets the binding slot index being replaced (-1 appends a new binding).</summary>
    public int TargetSlot => state.TargetSlot;

    /// <summary>Gets a live preview string while modifiers or chords are held during capture.</summary>
    public string LivePreview => state.LivePreview ?? string.Empty;

    /// <summary>Begins listening for a binding on <paramref name="action"/>, blocking all lower contexts until finished.</summary>
    public void Begin(InputActionId action, int slotIndex, InputCaptureFilter filter)
    {
        if (state.Active)
            Cancel();

        var kind = actions.TryGetDefinition(action, out var def) ? def.Kind : InputActionKind.Digital;
        gamepadPoller.Reset();
        state = new()
        {
            Active = true,
            TargetAction = action,
            TargetSlot = slotIndex,
            TargetKind = kind,
            Filter = filter,
            SkipInitialFrame = true,
            PendingModifier = Keys.Unknown,
            LivePreview = IdlePreview(filter),
            Lease = actions.RebindCaptureContext.Acquire()
        };
    }

    /// <summary>Cancels active capture and releases the blocking context lease.</summary>
    public void Cancel()
    {
        if (!state.Active)
            return;

        state.Lease.Dispose();
        state = default;
    }

    /// <summary>Polls hardware input during capture, returning a binding, <c>null</c>, or setting <paramref name="cancelled"/>.</summary>
    public InputBinding? Poll(out bool cancelled)
    {
        cancelled = false;

        if (!state.Active)
            return null;

        if (state.SkipInitialFrame)
        {
            state.SkipInitialFrame = false;
            return null;
        }

        var kb = actions.Keyboard;

        if (kb.IsKeyPressed(Keys.Escape))
        {
            Cancel();
            cancelled = true;
            return null;
        }

        if ((state.Filter & InputCaptureFilter.Keyboard) != 0 && TryPollKeyboard(kb, out var keyBinding))
            return Complete(keyBinding);

        if ((state.Filter & InputCaptureFilter.Mouse) != 0 && TryPollMouseButtons(out var mouseBinding))
            return Complete(mouseBinding);

        if ((state.Filter & (InputCaptureFilter.Mouse | InputCaptureFilter.MouseWheel)) != 0
            && TryPollMouseWheel(out var wheelBinding))
            return Complete(wheelBinding);

        if (gamepadPoller.TryPoll(state.Filter, state.TargetKind, out var padBinding, out var padCancelled))
        {
            if (padCancelled)
            {
                Cancel();
                cancelled = true;
                return null;
            }

            return Complete(padBinding!);
        }

        UpdateModifierPreview(kb);
        return null;
    }

    /// <summary>Finds existing actions in overlapping contexts that collide with <paramref name="candidate"/>.</summary>
    public void FindConflicts(InputActionId targetAction, InputBinding candidate, List<InputConflict> results) =>
        InputConflictFinder.FindBindingConflicts(actions, targetAction, candidate, results);

    /// <summary>Finds existing actions in overlapping contexts that already use <paramref name="candidateStep"/>.</summary>
    public void FindStepConflicts(InputActionId targetAction, InputStep candidateStep, List<InputConflict> results) =>
        InputConflictFinder.FindStepConflicts(actions, targetAction, candidateStep, results);

    private InputBinding Complete(InputBinding binding)
    {
        state.Lease.Dispose();
        state = default;
        return binding;
    }

    private bool TryPollKeyboard(Keyboard kb, [NotNullWhen(true)] out InputBinding? result)
    {
        result = null;
        var pressed = kb.PressedKeys;

        for (var i = 0; i < pressed.Length; i++)
        {
            var key = pressed[i];

            if (IsModifierKey(key))
            {
                state.PendingModifier = key;
                continue;
            }

            result = InputBinding.Key(key, AllowedModifiers(kb));
            return true;
        }

        if (state.PendingModifier != Keys.Unknown && kb.IsKeyReleased(state.PendingModifier))
        {
            var key = state.PendingModifier;
            state.PendingModifier = Keys.Unknown;
            result = InputBinding.Key(key);
            return true;
        }

        return false;
    }

    private bool TryPollMouseButtons([NotNullWhen(true)] out InputBinding? result)
    {
        var pressed = actions.Mouse.PressedButtons;

        if (pressed.IsEmpty)
        {
            result = null;
            return false;
        }

        result = InputBinding.Mouse(pressed[0], AllowedModifiers(actions.Keyboard));
        return true;
    }

    private bool TryPollMouseWheel([NotNullWhen(true)] out InputBinding? result)
    {
        var wheelY = actions.Mouse.Wheel.Y;

        if (wheelY == 0f)
        {
            result = null;
            return false;
        }

        var mods = AllowedModifiers(actions.Keyboard);

        if ((state.Filter & InputCaptureFilter.Analog) != 0 && state.TargetKind == InputActionKind.Axis)
        {
            result = InputBinding.WheelY(mods);
            return true;
        }

        var kind = wheelY > 0f ? InputSourceKind.MouseWheelUp : InputSourceKind.MouseWheelDown;
        result = InputBinding.Single(new(kind, 0, mods, GamepadButtons.None));
        return true;
    }

    private void UpdateModifierPreview(Keyboard kb)
    {
        var padPreview = gamepadPoller.GetChordPreview();

        if (padPreview != null)
        {
            state.LivePreview = padPreview;
            return;
        }

        var mods = ActiveModifiers(kb);
        state.LivePreview = mods == InputModifierMask.None
            ? IdlePreview(state.Filter)
            : prompts.FormatStep(InputStep.Modifier(mods), GamepadGlyphStyle.Generic) + "+...";
    }

    private static string IdlePreview(InputCaptureFilter filter) =>
        (filter & (InputCaptureFilter.Gamepad | InputCaptureFilter.RawJoystick)) != 0
            && (filter & InputCaptureFilter.Keyboard) == 0 ? "Press any controller button, trigger, or stick..." :
        (filter & (InputCaptureFilter.Mouse | InputCaptureFilter.Gamepad)) != 0 ? "Press any key or button..." :
        (filter & InputCaptureFilter.MouseWheel) != 0 ? "Press key or scroll..." : "Press a key...";

    private InputModifierMask AllowedModifiers(Keyboard kb) =>
        (state.Filter & InputCaptureFilter.AllowModifiers) != 0 ? ActiveModifiers(kb) : InputModifierMask.None;

    private static InputModifierMask ActiveModifiers(Keyboard kb)
    {
        var mask = InputModifierMask.None;
        if (kb.IsKeyDown(Keys.LeftControl) || kb.IsKeyDown(Keys.RightControl)) mask |= InputModifierMask.Control;
        if (kb.IsKeyDown(Keys.LeftAlt) || kb.IsKeyDown(Keys.RightAlt)) mask |= InputModifierMask.Alt;
        if (kb.IsKeyDown(Keys.LeftShift) || kb.IsKeyDown(Keys.RightShift)) mask |= InputModifierMask.Shift;
        if (kb.IsKeyDown(Keys.LeftSuper) || kb.IsKeyDown(Keys.RightSuper)) mask |= InputModifierMask.Super;
        return mask;
    }

    private static bool IsModifierKey(Keys key) =>
        key is Keys.LeftShift or Keys.RightShift or Keys.LeftControl or Keys.RightControl
            or Keys.LeftAlt or Keys.RightAlt or Keys.LeftSuper or Keys.RightSuper;

    private struct CaptureState
    {
        public bool Active;
        public bool SkipInitialFrame;
        public InputActionId TargetAction;
        public int TargetSlot;
        public InputActionKind TargetKind;
        public InputCaptureFilter Filter;
        public Keys PendingModifier;
        public string? LivePreview;
        public InputContextLease Lease;
    }
}
