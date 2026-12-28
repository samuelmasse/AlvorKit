namespace AlvorKit;

/// <summary>Polls unmapped raw joysticks (<c>Joy.Button*</c>, <c>Joy.Axis*+/-</c>, <c>Joy.Hat*</c>) with baseline snapshotting.</summary>
internal class InputRebindRawJoystickPoller(InputActions actions)
{
    private const float AxisCaptureThreshold = 0.65f;
    private const float AxisBaselineDelta = 0.55f;
    private const int RawAxesPerSlot = 16;
    private const int RawButtonsPerSlot = 64;
    private const int RawHatsPerSlot = 8;

    private readonly float[] rawBaseAxes = new float[Gamepads.MaxSlots * RawAxesPerSlot];
    private readonly float[] rawPrevAxes = new float[Gamepads.MaxSlots * RawAxesPerSlot];
    private readonly byte[] rawPrevButtons = new byte[Gamepads.MaxSlots * RawButtonsPerSlot];
    private readonly byte[] rawPrevHats = new byte[Gamepads.MaxSlots * RawHatsPerSlot];

    /// <summary>Snapshots resting raw-joystick positions so biased axes do not trigger false captures.</summary>
    internal void Reset()
    {
        var pads = actions.Gamepads;
        Span<float> axes = stackalloc float[RawAxesPerSlot];
        Span<byte> buttons = stackalloc byte[RawButtonsPerSlot];
        Span<byte> hats = stackalloc byte[RawHatsPerSlot];

        for (var slot = 0; slot < Gamepads.MaxSlots; slot++)
        {
            if (!pads.TryGetRawJoystick(slot, axes, out var ac, buttons, out var bc, hats, out var hc))
                continue;

            var aOff = slot * RawAxesPerSlot;
            var bOff = slot * RawButtonsPerSlot;
            var hOff = slot * RawHatsPerSlot;
            axes[..ac].CopyTo(rawBaseAxes.AsSpan(aOff, ac));
            axes[..ac].CopyTo(rawPrevAxes.AsSpan(aOff, ac));
            buttons[..bc].CopyTo(rawPrevButtons.AsSpan(bOff, bc));
            hats[..hc].CopyTo(rawPrevHats.AsSpan(hOff, hc));
        }
    }

    /// <summary>Polls raw joysticks according to <paramref name="filter"/> and returns any newly activated input.</summary>
    internal bool TryPoll(InputCaptureFilter filter, out InputBinding? result)
    {
        result = null;
        var pads = actions.Gamepads;
        var skipMapped = (filter & InputCaptureFilter.Gamepad) != 0;
        Span<float> axes = stackalloc float[RawAxesPerSlot];
        Span<byte> buttons = stackalloc byte[RawButtonsPerSlot];
        Span<byte> hats = stackalloc byte[RawHatsPerSlot];

        for (var slot = 0; slot < Gamepads.MaxSlots; slot++)
        {
            if (skipMapped && pads.IsConnected(slot))
                continue;

            if (!pads.TryGetRawJoystick(slot, axes, out var ac, buttons, out var bc, hats, out var hc))
                continue;

            var aOff = slot * RawAxesPerSlot;
            var bOff = slot * RawButtonsPerSlot;
            var hOff = slot * RawHatsPerSlot;
            var found = FindRawEdge(axes[..ac], buttons[..bc], hats[..hc], aOff, bOff, hOff);
            axes[..ac].CopyTo(rawPrevAxes.AsSpan(aOff, ac));
            buttons[..bc].CopyTo(rawPrevButtons.AsSpan(bOff, bc));
            hats[..hc].CopyTo(rawPrevHats.AsSpan(hOff, hc));

            if (found != null)
            {
                result = found;
                return true;
            }
        }

        return false;
    }

    private InputBinding? FindRawEdge(
        ReadOnlySpan<float> axes, ReadOnlySpan<byte> buttons, ReadOnlySpan<byte> hats, int aOff, int bOff, int hOff)
    {
        for (var i = 0; i < buttons.Length; i++)
        {
            if (buttons[i] != 0 && rawPrevButtons[bOff + i] == 0)
                return InputBinding.Single(new(InputSourceKind.RawJoystickButton, i, InputModifierMask.None, GamepadButtons.None));
        }

        for (var i = 0; i < hats.Length; i++)
        {
            var newlyPressed = (byte)(hats[i] & ~rawPrevHats[hOff + i]);

            for (var bit = 1; bit <= 8; bit <<= 1)
            {
                if ((newlyPressed & bit) != 0)
                    return RawStep(InputSourceKind.RawJoystickHat, (i << 8) | bit);
            }
        }

        for (var i = 0; i < axes.Length; i++)
        {
            var cur = axes[i];
            var prev = rawPrevAxes[aOff + i];

            if (MathF.Abs(cur - rawBaseAxes[aOff + i]) < AxisBaselineDelta)
                continue;

            if (cur >= AxisCaptureThreshold && prev < AxisCaptureThreshold)
                return InputBinding.Single(new(InputSourceKind.RawJoystickAxisPositive, i, InputModifierMask.None, GamepadButtons.None));

            if (cur <= -AxisCaptureThreshold && prev > -AxisCaptureThreshold)
                return InputBinding.Single(new(InputSourceKind.RawJoystickAxisNegative, i, InputModifierMask.None, GamepadButtons.None));
        }

        return null;
    }

    private static InputBinding RawStep(InputSourceKind kind, int code) =>
        InputBinding.Single(new(kind, code, InputModifierMask.None, GamepadButtons.None));
}
