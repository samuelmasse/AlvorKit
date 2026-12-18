namespace AlvorKit;

/// <summary>Interactive press-to-bind capture controller supporting standalone modifiers, chords, mouse, and gamepads.</summary>
public class InputRebindCapture(InputActions actions, InputPromptFormatter prompts)
{
    private const float TriggerCaptureThreshold = 0.55f;
    private const float StickCaptureThreshold = 0.65f;

    private CaptureState state;

    /// <summary>Gets whether interactive capture is currently listening for hardware input.</summary>
    public bool IsCapturing => state.Active;

    /// <summary>Gets the action currently being rebound, if any.</summary>
    public InputActionId TargetAction => state.TargetAction;

    /// <summary>Gets the binding slot index being replaced (-1 appends a new binding).</summary>
    public int TargetSlot => state.TargetSlot;

    /// <summary>Gets a live preview string while modifiers are held during capture.</summary>
    public string LivePreview => state.LivePreview ?? string.Empty;

    /// <summary>Begins listening for a binding on <paramref name="action"/>, blocking all lower contexts until finished.</summary>
    public void Begin(InputActionId action, int slotIndex, InputCaptureFilter filter)
    {
        if (state.Active)
            Cancel();

        state = new()
        {
            Active = true,
            TargetAction = action,
            TargetSlot = slotIndex,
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

        if ((state.Filter & InputCaptureFilter.Gamepad) != 0 && TryPollGamepad(out var padBinding, out var padCancelled))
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

    /// <summary>Finds existing actions in the same or always-overlapping context that share <paramref name="candidate"/>.</summary>
    public void FindConflicts(InputActionId targetAction, InputBinding candidate, List<InputConflict> results)
    {
        results.Clear();
        var definitions = actions.Definitions;

        for (var i = 0; i < definitions.Count; i++)
        {
            var def = definitions[i];

            if (def.Id == targetAction)
                continue;

            var sameContext = def.Id.Context.Equals(targetAction.Context, StringComparison.Ordinal);
            var engineOverlap = def.Id.Context.Equals("Engine", StringComparison.Ordinal)
                || targetAction.Context.Equals("Engine", StringComparison.Ordinal);

            if (!sameContext && !engineOverlap)
                continue;

            var existing = def.Bindings;

            for (var s = 0; s < existing.Length; s++)
            {
                if (existing[s].Equals(candidate))
                    results.Add(new(def.Id, def.DisplayName, def.Category, existing[s], s));
            }
        }
    }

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

        var kind = wheelY > 0f ? InputSourceKind.MouseWheelUp : InputSourceKind.MouseWheelDown;
        result = InputBinding.Single(new(kind, 0, AllowedModifiers(actions.Keyboard), GamepadButtons.None));
        return true;
    }

    private bool TryPollGamepad(out InputBinding? result, out bool cancelled)
    {
        result = null;
        cancelled = false;
        var pads = actions.Gamepads;

        for (var slot = 0; slot < Gamepads.MaxSlots; slot++)
        {
            if (!pads.IsConnected(slot))
                continue;

            var allowChord = (state.Filter & InputCaptureFilter.AllowModifiers) != 0;
            var ltDown = pads.Axis(slot, GamepadAxis.LeftTrigger) >= TriggerCaptureThreshold;
            var ltPrev = pads.PreviousAxis(slot, GamepadAxis.LeftTrigger) >= TriggerCaptureThreshold;
            var ltChord = allowChord && ltDown ? GamepadTriggerMask.Left : GamepadTriggerMask.None;

            if (pads.IsButtonPressed(slot, GamepadButtons.Back))
            {
                if (ltChord != GamepadTriggerMask.None)
                {
                    result = InputBinding.Gamepad(GamepadButtons.Back, ltChord);
                    return true;
                }

                cancelled = true;
                return true;
            }

            if (allowChord && ltDown && !ltPrev)
            {
                state.PendingGamepadTrigger = GamepadTriggerMask.Left;
                continue;
            }

            for (var bit = 0; bit < 15; bit++)
            {
                var button = (GamepadButtons)(1 << bit);

                if (pads.IsButtonPressed(slot, button))
                {
                    result = InputBinding.Gamepad(button, ltChord);
                    return true;
                }
            }

            if ((!allowChord && TryPollTrigger(pads, slot, GamepadAxis.LeftTrigger, GamepadTriggerMask.None, out result))
                || TryPollTrigger(pads, slot, GamepadAxis.RightTrigger, ltChord, out result))
                return true;

            if (state.PendingGamepadTrigger == GamepadTriggerMask.Left && !ltDown && ltPrev)
            {
                result = InputBinding.GamepadAxis(GamepadAxis.LeftTrigger);
                return true;
            }

            if (TryPollStickDirection(pads, slot, GamepadAxis.LeftX, out result)
                || TryPollStickDirection(pads, slot, GamepadAxis.LeftY, out result)
                || TryPollStickDirection(pads, slot, GamepadAxis.RightX, out result)
                || TryPollStickDirection(pads, slot, GamepadAxis.RightY, out result))
                return true;
        }

        return false;
    }

    private static bool TryPollTrigger(
        Gamepads pads, int slot, GamepadAxis axis, GamepadTriggerMask chord, out InputBinding? binding)
    {
        if (pads.Axis(slot, axis) >= TriggerCaptureThreshold && pads.PreviousAxis(slot, axis) < TriggerCaptureThreshold)
        {
            binding = InputBinding.GamepadAxis(axis, chord);
            return true;
        }

        binding = null;
        return false;
    }

    private static bool TryPollStickDirection(Gamepads pads, int slot, GamepadAxis axis, out InputBinding? binding)
    {
        var cur = pads.Axis(slot, axis);
        var prev = pads.PreviousAxis(slot, axis);
        var kind = cur >= StickCaptureThreshold && prev < StickCaptureThreshold
            ? InputSourceKind.GamepadAxisPositive
            : cur <= -StickCaptureThreshold && prev > -StickCaptureThreshold
                ? InputSourceKind.GamepadAxisNegative
                : (InputSourceKind?)null;

        if (kind is null)
        {
            binding = null;
            return false;
        }

        binding = InputBinding.Single(new(kind.Value, (int)axis, InputModifierMask.None, GamepadButtons.None));
        return true;
    }

    private void UpdateModifierPreview(Keyboard kb)
    {
        if (state.PendingGamepadTrigger == GamepadTriggerMask.Left)
        {
            var glyph = actions.Devices.ResolveGlyphStyle(actions.Settings.Gamepad.GlyphPreference);
            state.LivePreview = prompts.FormatStep(InputStep.GamepadAxis(GamepadAxis.LeftTrigger), glyph) + "+...";
            return;
        }

        var mods = ActiveModifiers(kb);
        state.LivePreview = mods == InputModifierMask.None
            ? IdlePreview(state.Filter)
            : prompts.FormatStep(InputStep.Modifier(mods), GamepadGlyphStyle.Generic) + "+...";
    }

    private static string IdlePreview(InputCaptureFilter filter) =>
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
        public InputCaptureFilter Filter;
        public Keys PendingModifier;
        public GamepadTriggerMask PendingGamepadTrigger;
        public string? LivePreview;
        public InputContextLease Lease;
    }
}
