namespace AlvorKit;

/// <summary>Polls mapped gamepads (buttons, LT/LB chords, triggers, sticks) and delegates raw joysticks during capture.</summary>
internal class InputRebindGamepadPoller(InputActions actions, InputPromptFormatter prompts)
{
    private const float TriggerCaptureThreshold = 0.55f;
    private const float StickCaptureThreshold = 0.65f;

    private readonly InputRebindRawJoystickPoller rawPoller = new(actions);
    private PollState state;

    /// <summary>Resets pending chord state and snapshots resting raw-joystick positions.</summary>
    internal void Reset()
    {
        state = default;
        rawPoller.Reset();
    }

    /// <summary>Returns a live chord preview label when LT or LB is held, or <c>null</c> if none is pending.</summary>
    internal string? GetChordPreview()
    {
        var glyph = actions.Devices.ResolveGlyphStyle(actions.Settings.Gamepad.GlyphPreference);

        if (state.PendingTrigger == GamepadTriggerMask.Left)
            return prompts.FormatStep(InputStep.GamepadAxis(GamepadAxis.LeftTrigger), glyph) + "+...";

        if (state.PendingButton != GamepadButtons.None)
            return prompts.FormatStep(InputStep.Gamepad(state.PendingButton), glyph) + "+...";

        return null;
    }

    /// <summary>Polls mapped gamepads and raw joysticks according to <paramref name="filter"/> and <paramref name="targetKind"/>.</summary>
    internal bool TryPoll(
        InputCaptureFilter filter,
        InputActionKind targetKind,
        out InputBinding? result,
        out bool cancelled)
    {
        result = null;
        cancelled = false;

        if ((filter & InputCaptureFilter.Gamepad) != 0
            && TryPollMappedGamepads(filter, targetKind, out result, out cancelled))
            return true;

        if ((filter & (InputCaptureFilter.Gamepad | InputCaptureFilter.RawJoystick)) != 0
            && rawPoller.TryPoll(filter, out result))
            return true;

        return false;
    }

    private bool TryPollMappedGamepads(
        InputCaptureFilter filter, InputActionKind targetKind, out InputBinding? result, out bool cancelled)
    {
        result = null;
        cancelled = false;
        var pads = actions.Gamepads;
        var allowChord = (filter & InputCaptureFilter.AllowModifiers) != 0;
        var allowAnalog = (filter & InputCaptureFilter.Analog) != 0;

        for (var slot = 0; slot < Gamepads.MaxSlots; slot++)
        {
            if (!pads.IsConnected(slot))
                continue;

            var ltDown = pads.Axis(slot, GamepadAxis.LeftTrigger) >= TriggerCaptureThreshold;
            var ltPrev = pads.PreviousAxis(slot, GamepadAxis.LeftTrigger) >= TriggerCaptureThreshold;
            var ltChord = allowChord && ltDown ? GamepadTriggerMask.Left : GamepadTriggerMask.None;
            var lbDown = allowChord && !ltDown && pads.IsButtonDown(slot, GamepadButtons.LeftBumper);

            if (pads.IsButtonPressed(slot, GamepadButtons.Back))
            {
                if (ltChord != GamepadTriggerMask.None) { result = InputBinding.Gamepad(GamepadButtons.Back, ltChord); return true; }
                if (lbDown) { result = InputBinding.Gamepad(GamepadButtons.Back, GamepadButtons.LeftBumper); return true; }
                cancelled = true;
                return true;
            }

            if (allowChord && ltDown && !ltPrev) { state.PendingTrigger = GamepadTriggerMask.Left; continue; }

            if (allowChord && !ltDown && pads.IsButtonPressed(slot, GamepadButtons.LeftBumper))
            {
                state.PendingButton = GamepadButtons.LeftBumper;
                continue;
            }

            if (TryPollMappedButtons(pads, slot, ltChord, lbDown, out result))
                return true;

            if ((!allowChord && TryPollTrigger(pads, slot, GamepadAxis.LeftTrigger, GamepadTriggerMask.None, out result))
                || TryPollTrigger(pads, slot, GamepadAxis.RightTrigger, ltChord, out result))
                return true;

            if (state.PendingTrigger == GamepadTriggerMask.Left && !ltDown && ltPrev)
            {
                state.PendingTrigger = GamepadTriggerMask.None;
                result = InputBinding.GamepadAxis(GamepadAxis.LeftTrigger);
                return true;
            }

            if (state.PendingButton != GamepadButtons.None && pads.IsButtonReleased(slot, state.PendingButton))
            {
                result = InputBinding.Gamepad(state.PendingButton);
                state.PendingButton = GamepadButtons.None;
                return true;
            }

            if (TryPollSticks(pads, slot, allowAnalog, targetKind, out result))
                return true;
        }

        return false;
    }

    private bool TryPollMappedButtons(
        Gamepads pads, int slot, GamepadTriggerMask ltChord, bool lbChord, out InputBinding? result)
    {
        for (var bit = 0; bit < 15; bit++)
        {
            var button = (GamepadButtons)(1 << bit);

            if (!pads.IsButtonPressed(slot, button))
                continue;

            if (lbChord && button == GamepadButtons.LeftBumper)
                continue;

            state.PendingButton = GamepadButtons.None;
            state.PendingTrigger = GamepadTriggerMask.None;
            result = ltChord != GamepadTriggerMask.None
                ? InputBinding.Gamepad(button, ltChord)
                : lbChord
                    ? InputBinding.Gamepad(button, GamepadButtons.LeftBumper)
                    : InputBinding.Gamepad(button);
            return true;
        }

        result = null;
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

    private static bool TryPollSticks(
        Gamepads pads, int slot, bool allowAnalog, InputActionKind targetKind, out InputBinding? binding)
    {
        if (allowAnalog && targetKind == InputActionKind.Vector2)
        {
            if (StickCrossed(pads, slot, GamepadAxis.LeftX) || StickCrossed(pads, slot, GamepadAxis.LeftY))
            {
                binding = InputBinding.Stick(GamepadStick.Left);
                return true;
            }

            if (StickCrossed(pads, slot, GamepadAxis.RightX) || StickCrossed(pads, slot, GamepadAxis.RightY))
            {
                binding = InputBinding.Stick(GamepadStick.Right);
                return true;
            }
        }
        else if (allowAnalog && targetKind == InputActionKind.Axis)
        {
            ReadOnlySpan<GamepadAxis> axes = [GamepadAxis.LeftX, GamepadAxis.LeftY, GamepadAxis.RightX, GamepadAxis.RightY];

            for (var i = 0; i < axes.Length; i++)
            {
                if (StickCrossed(pads, slot, axes[i]))
                {
                    binding = InputBinding.GamepadAxis(axes[i]);
                    return true;
                }
            }
        }

        return TryPollStickDirection(pads, slot, GamepadAxis.LeftX, out binding)
            || TryPollStickDirection(pads, slot, GamepadAxis.LeftY, out binding)
            || TryPollStickDirection(pads, slot, GamepadAxis.RightX, out binding)
            || TryPollStickDirection(pads, slot, GamepadAxis.RightY, out binding);
    }

    private static bool StickCrossed(Gamepads pads, int slot, GamepadAxis axis) =>
        MathF.Abs(pads.Axis(slot, axis)) >= StickCaptureThreshold
        && MathF.Abs(pads.PreviousAxis(slot, axis)) < StickCaptureThreshold;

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

    private struct PollState
    {
        public GamepadTriggerMask PendingTrigger;
        public GamepadButtons PendingButton;
    }
}
