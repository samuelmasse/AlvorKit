namespace AlvorKit;

/// <summary>Updates retained digital gesture, repeat, toggle, and digital-step state for evaluated input actions.</summary>
internal static class InputActionStateUpdater
{
    /// <summary>Updates a digital action's hold, press, release, repeat, tap, long-hold, double-tap, and toggle state.</summary>
    internal static void ApplyDigital(
        double delta,
        InputActionOptions options,
        InputSettings settings,
        bool physicalDown,
        bool physicalPressed,
        bool physicalReleased,
        bool nativeRepeated,
        float value,
        ref DigitalActionState state)
    {
        state.ClearEdges();

        if (state.HasPendingTap)
        {
            state.TimeSinceLastTap += delta;

            if (state.TimeSinceLastTap > options.DoubleTapWindowSeconds)
                state.HasPendingTap = false;
        }

        if (TryHandleSuppressed(options, physicalDown, physicalPressed, ref state))
            return;

        var rose = physicalPressed;
        var fell = physicalReleased || (!physicalDown && state.PhysicalDown);

        if (rose)
        {
            if (state.HasPendingTap && state.TimeSinceLastTap <= options.DoubleTapWindowSeconds)
            {
                state.WasDoubleTapped = true;
                state.HasPendingTap = false;
            }
            else
            {
                state.HasPendingTap = true;
                state.TimeSinceLastTap = 0;
            }

            state.HoldDuration = 0;
            state.LongHoldFired = false;
            state.RepeatTimer = settings.Timing.RepeatDelay;
        }

        var syntheticRepeat = false;

        if (physicalDown && !rose)
        {
            state.HoldDuration += delta;

            if (!state.LongHoldFired && state.HoldDuration >= options.HoldMinSeconds)
            {
                state.LongHoldFired = true;
                state.WasHeldLong = true;
            }

            state.RepeatTimer -= delta;

            if (state.RepeatTimer <= 0)
            {
                syntheticRepeat = true;
                state.RepeatTimer = MathF.Max(0.02f, settings.Timing.RepeatInterval);
            }
        }

        if (fell)
        {
            if (state.HoldDuration <= options.TapMaxSeconds && !state.LongHoldFired)
                state.WasTapped = true;

            state.HoldDuration = 0;
            state.LongHoldFired = false;
            state.RepeatTimer = 0;
        }

        state.PhysicalDown = physicalDown;
        state.IsHeldLong = physicalDown && state.LongHoldFired;

        if (options.Behavior == InputBehaviorMode.Toggle)
        {
            if (rose)
            {
                state.ToggleActive = !state.ToggleActive;
                state.WasPressed = state.ToggleActive;
                state.WasReleased = !state.ToggleActive;
            }

            state.IsDown = state.ToggleActive;
            state.WasRepeated = state.WasPressed;
            state.Value = state.ToggleActive ? 1f : 0f;
        }
        else
        {
            state.IsDown = physicalDown;
            state.WasPressed = rose;
            state.WasReleased = fell;
            state.WasRepeated = rose || nativeRepeated || syntheticRepeat;
            state.Value = Math.Clamp(value, 0f, 1f);
        }
    }

    /// <summary>Computes a stepped discrete direction (-1, 0, or +1) with press and repeat cadence.</summary>
    internal static int ComputeDigitalStep(
        double delta, float value, bool impulseOnly, InputTimingSettings timing, ref int heldDirection, ref double timer)
    {
        if (impulseOnly)
            return value != 0f ? MathF.Sign(value) : 0;

        var dir = MathF.Abs(value) >= 0.45f ? MathF.Sign(value) : 0;

        if (dir == 0)
        {
            heldDirection = 0;
            timer = 0;
            return 0;
        }

        if (dir != heldDirection)
        {
            heldDirection = dir;
            timer = timing.RepeatDelay;
            return dir;
        }

        timer -= delta;

        if (timer <= 0)
        {
            timer = MathF.Max(0.02f, timing.RepeatInterval);
            return dir;
        }

        return 0;
    }

    /// <summary>Clears live outputs for actions belonging to an inactive context.</summary>
    internal static void ClearInactiveContextActions(
        InputContext context,
        IReadOnlyList<InputActionDefinition> definitions,
        InputContext[] actionContexts,
        DigitalActionState[] digitals,
        AxisActionState[] axes,
        Vector2ActionState[] vectors)
    {
        for (var i = 0; i < definitions.Count; i++)
        {
            if (!ReferenceEquals(actionContexts[i], context))
                continue;

            if (definitions[i].Kind == InputActionKind.Digital)
                digitals[i].ClearOutput();
            else if (definitions[i].Kind == InputActionKind.Axis)
                axes[i].ClearOutput();
            else vectors[i].ClearOutput();
        }
    }

    private static bool TryHandleSuppressed(
        InputActionOptions options,
        bool physicalDown,
        bool physicalPressed,
        ref DigitalActionState state)
    {
        if (state.SuppressedUntilRelease)
        {
            if (!physicalDown && !physicalPressed)
                state.SuppressedUntilRelease = false;

            state.PhysicalDown = physicalDown;
            SetSuppressedOutput(options, ref state);
            return true;
        }

        if (state.WaitingForRelease)
        {
            if (physicalPressed)
                state.WaitingForRelease = false;
            else
            {
                if (!physicalDown)
                    state.WaitingForRelease = false;

                state.PhysicalDown = false;
                SetSuppressedOutput(options, ref state);
                return true;
            }
        }

        if (!state.PhysicalDown && physicalDown && !physicalPressed)
        {
            state.WaitingForRelease = true;
            SetSuppressedOutput(options, ref state);
            return true;
        }

        return false;
    }

    private static void SetSuppressedOutput(InputActionOptions options, ref DigitalActionState state)
    {
        state.IsDown = options.Behavior == InputBehaviorMode.Toggle && state.ToggleActive;
        state.Value = state.IsDown ? 1f : 0f;
    }
}
