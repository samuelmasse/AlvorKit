namespace AlvorKit;

/// <summary>Evaluates gamepad and raw joystick <see cref="InputStep"/> bindings without allocating.</summary>
internal class InputStepGamepadEvaluator(Gamepads gamepads, InputDeviceTracker devices)
{
    private readonly float[] rawAxes = new float[16];
    private readonly byte[] rawButtons = new byte[64];
    private readonly byte[] rawHats = new byte[8];

    /// <summary>Samples a gamepad or raw joystick step honoring player routing, deadzones, and trigger hysteresis.</summary>
    internal InputStepSample Sample(
        InputStep step,
        InputPlayerRouting routing,
        InputSettings settings,
        InputBindingProcessors processors,
        InputConsumedState consumed,
        bool wasPreviouslyDown)
    {
        if (consumed.IsGamepadBlocked)
            return default;

        if (step.Source is InputSourceKind.RawJoystickButton or InputSourceKind.RawJoystickAxisPositive
            or InputSourceKind.RawJoystickAxisNegative or InputSourceKind.RawJoystickHat)
        {
            var rawSlot = routing.GamepadSlot >= 0 ? routing.GamepadSlot : devices.ResolveConnectedSlot();
            return rawSlot >= 0 ? SampleRawJoystick(step, rawSlot, wasPreviouslyDown) : default;
        }

        if (routing.GamepadSlot >= 0)
        {
            var slot = devices.ResolveConnectedSlotByOrdinal(routing.GamepadSlot);
            return slot >= 0 && gamepads.IsConnected(slot)
                ? SampleMappedSlot(step, slot, settings, processors, consumed, wasPreviouslyDown)
                : default;
        }

        return SampleAnyConnectedSlot(step, settings, processors, consumed, wasPreviouslyDown);
    }

    private InputStepSample SampleAnyConnectedSlot(
        InputStep step,
        InputSettings settings,
        InputBindingProcessors processors,
        InputConsumedState consumed,
        bool wasPreviouslyDown)
    {
        InputStepSample best = default;

        for (var slot = 0; slot < Gamepads.MaxSlots; slot++)
        {
            if (!gamepads.IsConnected(slot))
                continue;

            var sample = SampleMappedSlot(step, slot, settings, processors, consumed, wasPreviouslyDown);
            var strongerScalar = MathF.Abs(sample.Scalar) > MathF.Abs(best.Scalar);
            var strongerVector = sample.Vector.LengthSquared > best.Vector.LengthSquared;
            var isStronger = strongerScalar || strongerVector;

            if (sample.Pressed || sample.Down)
            {
                if ((!best.Pressed && !best.Down) || (sample.Pressed && !best.Pressed) || isStronger)
                    best = sample;
            }
            else if (!best.Down && !best.Pressed && (sample.Released || isStronger))
                best = sample;
        }

        return best;
    }

    private InputStepSample SampleMappedSlot(
        InputStep step,
        int slot,
        InputSettings settings,
        InputBindingProcessors processors,
        InputConsumedState consumed,
        bool wasPreviouslyDown)
    {
        if (step.ChordButton != GamepadButtons.None && !gamepads.IsButtonDown(slot, step.ChordButton))
            return default;

        if (step.ChordTriggers != GamepadTriggerMask.None && !AreChordTriggersDown(slot, step.ChordTriggers, settings))
            return default;

        return step.Source switch
        {
            InputSourceKind.GamepadButton => SampleButton(step, slot, consumed),
            InputSourceKind.GamepadAxis or InputSourceKind.GamepadAxisPositive or InputSourceKind.GamepadAxisNegative =>
                SampleAxis(step, slot, settings, processors, consumed, wasPreviouslyDown),
            InputSourceKind.GamepadStick => SampleStick(step, slot, settings, processors, consumed),
            _ => default
        };
    }

    private bool AreChordTriggersDown(int slot, GamepadTriggerMask triggers, InputSettings settings)
    {
        var threshold = settings.Gamepad.TriggerThreshold.X;

        if ((triggers & GamepadTriggerMask.Left) != 0 && gamepads.Axis(slot, GamepadAxis.LeftTrigger) < threshold)
            return false;

        if ((triggers & GamepadTriggerMask.Right) != 0 && gamepads.Axis(slot, GamepadAxis.RightTrigger) < threshold)
            return false;

        return true;
    }

    private InputStepSample SampleButton(InputStep step, int slot, InputConsumedState consumed)
    {
        var button = (GamepadButtons)step.Code;

        if (consumed.IsGamepadButtonConsumed(slot, button))
            return default;

        var down = gamepads.IsButtonDown(slot, button);
        var pressed = gamepads.IsButtonPressed(slot, button);
        var released = gamepads.IsButtonReleased(slot, button);
        return new(down, pressed, released, pressed, down ? 1f : 0f, Vec2.Zero, slot, false);
    }

    private InputStepSample SampleAxis(
        InputStep step,
        int slot,
        InputSettings settings,
        InputBindingProcessors processors,
        InputConsumedState consumed,
        bool wasPreviouslyDown)
    {
        var axis = (GamepadAxis)step.Code;

        if (consumed.IsGamepadAxisConsumed(slot, axis))
            return default;

        var raw = gamepads.Axis(slot, axis);
        var prevRaw = gamepads.PreviousAxis(slot, axis);

        if (axis is GamepadAxis.LeftTrigger or GamepadAxis.RightTrigger)
            return SampleTrigger(raw, prevRaw, slot, settings, processors, wasPreviouslyDown);

        var dz = axis is GamepadAxis.LeftX or GamepadAxis.LeftY
            ? settings.Gamepad.LeftStickDeadzone
            : settings.Gamepad.RightStickDeadzone;
        var inner = processors.DeadzoneInner ?? dz.X;
        var outer = processors.DeadzoneOuter ?? dz.Y;
        var scaled = InputMath.RescaleAxis(raw, inner, outer);
        var prevScaled = InputMath.RescaleAxis(prevRaw, inner, outer);

        if (step.Source is InputSourceKind.GamepadAxisPositive or InputSourceKind.GamepadAxisNegative)
        {
            var sign = step.Source == InputSourceKind.GamepadAxisPositive ? 1f : -1f;
            var val = MathF.Max(0f, scaled * sign);
            var prevVal = MathF.Max(0f, prevScaled * sign);
            var active = val >= 0.4f;
            var pressed = active && !wasPreviouslyDown && prevVal < 0.4f;
            return new(active, pressed, !active && wasPreviouslyDown, false, val, Vec2.Zero, slot, false);
        }

        return new(scaled != 0f, false, false, false, scaled, Vec2.Zero, slot, false);
    }

    private static InputStepSample SampleTrigger(
        float raw,
        float prevRaw,
        int slot,
        InputSettings settings,
        InputBindingProcessors processors,
        bool wasPreviouslyDown)
    {
        var hasDz = processors.DeadzoneInner.HasValue || processors.DeadzoneOuter.HasValue;
        var inner = processors.DeadzoneInner ?? 0f;
        var outer = processors.DeadzoneOuter ?? 1f;
        var trig = hasDz ? InputMath.RescaleAxis(raw, inner, outer) : raw;
        var prevTrig = hasDz ? InputMath.RescaleAxis(prevRaw, inner, outer) : prevRaw;
        var threshold = settings.Gamepad.TriggerThreshold;
        var active = InputMath.EvaluateTriggerHysteresis(trig, wasPreviouslyDown, threshold.X, threshold.Y);
        var pressed = active && !wasPreviouslyDown && prevTrig < threshold.X;
        return new(active, pressed, !active && wasPreviouslyDown, false, trig, Vec2.Zero, slot, false);
    }

    private InputStepSample SampleStick(
        InputStep step, int slot, InputSettings settings, InputBindingProcessors processors, InputConsumedState consumed)
    {
        var isLeft = step.Code == 0;
        var axisX = isLeft ? GamepadAxis.LeftX : GamepadAxis.RightX;
        var axisY = isLeft ? GamepadAxis.LeftY : GamepadAxis.RightY;

        if (consumed.IsGamepadAxisConsumed(slot, axisX) || consumed.IsGamepadAxisConsumed(slot, axisY))
            return default;

        var raw = new Vec2(gamepads.Axis(slot, axisX), gamepads.Axis(slot, axisY));
        var dz = isLeft ? settings.Gamepad.LeftStickDeadzone : settings.Gamepad.RightStickDeadzone;
        var inner = processors.DeadzoneInner ?? dz.X;
        var outer = processors.DeadzoneOuter ?? dz.Y;
        var processed = InputMath.ApplyDeadzone(raw, inner, outer, settings.Gamepad.DeadzoneMode);
        return new(processed != Vec2.Zero, false, false, false, processed.Length, processed, slot, false);
    }

    private InputStepSample SampleRawJoystick(InputStep step, int slot, bool wasPreviouslyDown)
    {
        if (!gamepads.TryGetRawJoystick(slot, rawAxes, out var axisCount, rawButtons, out var buttonCount, rawHats, out var hatCount))
            return default;

        if (step.Source == InputSourceKind.RawJoystickButton && (uint)step.Code < (uint)buttonCount)
        {
            var down = rawButtons[step.Code] != 0;
            return new(down, down && !wasPreviouslyDown, !down && wasPreviouslyDown, false, down ? 1f : 0f, Vec2.Zero, slot, false);
        }

        if (step.Source is InputSourceKind.RawJoystickAxisPositive or InputSourceKind.RawJoystickAxisNegative
            && (uint)step.Code < (uint)axisCount)
        {
            var val = step.Source == InputSourceKind.RawJoystickAxisPositive
                ? MathF.Max(0f, rawAxes[step.Code])
                : MathF.Max(0f, -rawAxes[step.Code]);
            var down = val >= 0.4f;
            return new(down, down && !wasPreviouslyDown, !down && wasPreviouslyDown, false, val, Vec2.Zero, slot, false);
        }

        if (step.Source == InputSourceKind.RawJoystickHat)
        {
            var hatIndex = step.Code >> 8;
            var mask = (byte)(step.Code & 0xFF);

            if ((uint)hatIndex < (uint)hatCount)
            {
                var down = (rawHats[hatIndex] & mask) != 0;
                return new(down, down && !wasPreviouslyDown, !down && wasPreviouslyDown, false, down ? 1f : 0f, Vec2.Zero, slot, false);
            }
        }

        return default;
    }
}
