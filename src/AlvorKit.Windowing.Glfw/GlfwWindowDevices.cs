namespace AlvorKit;

/// <summary>Bridges GLFW gamepad polling, identity queries, raw joystick reads, and layout-aware key labels.</summary>
[ExcludeFromCodeCoverage]
internal class GlfwWindowDevices(Glfw glfw)
{
    /// <summary>Reads mapped gamepad state with GLFW trigger axes normalized from [-1, 1] to [0, 1].</summary>
    internal bool TryGetGamepad(int index, out GamepadState state)
    {
        state = default;

        if ((uint)index > (uint)GlfwJoystick.Last || !glfw.GetGamepadState(index, out var gamepad))
            return false;

        var buttons = GamepadButtons.None;

        for (var i = 0; i <= (int)GlfwGamepadButton.Last; i++)
        {
            if (gamepad.Buttons[i] != 0)
                buttons |= (GamepadButtons)(1 << i);
        }

        state = new(
            buttons,
            (gamepad.Axes[(int)GlfwGamepadAxis.LeftX], gamepad.Axes[(int)GlfwGamepadAxis.LeftY]),
            (gamepad.Axes[(int)GlfwGamepadAxis.RightX], gamepad.Axes[(int)GlfwGamepadAxis.RightY]),
            NormalizeTrigger(gamepad.Axes[(int)GlfwGamepadAxis.LeftTrigger]),
            NormalizeTrigger(gamepad.Axes[(int)GlfwGamepadAxis.RightTrigger]));
        return true;
    }

    /// <summary>Reads identity and glyph metadata for a connected controller slot.</summary>
    internal bool TryGetGamepadInfo(int index, out GamepadInfo info)
    {
        info = new(index, false, false, string.Empty, string.Empty, GamepadGlyphStyle.Generic);

        if ((uint)index > (uint)GlfwJoystick.Last || !glfw.JoystickPresent(index))
            return false;

        var isGamepad = glfw.JoystickIsGamepad(index);
        string? name = null;

        if (isGamepad)
            glfw.GetGamepadName(index, out name);

        if (string.IsNullOrEmpty(name))
            glfw.GetJoystickName(index, out name);

        glfw.GetJoystickGUID(index, out var guid);
        var resolvedName = name ?? string.Empty;
        var resolvedGuid = guid ?? string.Empty;
        info = new(index, true, isGamepad, resolvedName, resolvedGuid, GamepadInfo.InferGlyphStyle(resolvedName, resolvedGuid));
        return true;
    }

    /// <summary>Copies raw unmapped joystick axes, buttons, and hats into caller-supplied spans.</summary>
    internal bool TryGetRawJoystick(
        int index,
        Span<float> axes,
        out int axisCount,
        Span<byte> buttons,
        out int buttonCount,
        Span<byte> hats,
        out int hatCount)
    {
        axisCount = 0;
        buttonCount = 0;
        hatCount = 0;

        if ((uint)index > (uint)GlfwJoystick.Last || !glfw.JoystickPresent(index))
            return false;

        var srcAxes = glfw.GetJoystickAxes(index);
        axisCount = Math.Min(srcAxes.Length, axes.Length);
        srcAxes[..axisCount].CopyTo(axes);

        var srcButtons = glfw.GetJoystickButtons(index);
        buttonCount = Math.Min(srcButtons.Length, buttons.Length);
        srcButtons[..buttonCount].CopyTo(buttons);

        var srcHats = glfw.GetJoystickHats(index);
        hatCount = Math.Min(srcHats.Length, hats.Length);
        srcHats[..hatCount].CopyTo(hats);
        return true;
    }

    /// <summary>Applies SDL GameControllerDB-format mapping text to GLFW.</summary>
    internal bool UpdateGamepadMappings(string mappings) =>
        !string.IsNullOrWhiteSpace(mappings) && glfw.UpdateGamepadMappings(mappings);

    /// <summary>Writes the localized OS keyboard-layout key label into <paramref name="destination"/>.</summary>
    internal bool TryGetKeyName(Keys key, Span<char> destination, out int written)
    {
        written = 0;

        if (key == Keys.Unknown || destination.IsEmpty)
            return false;

        glfw.GetKeyName((GlfwKey)(int)key, 0, destination, out var name);

        if (name.IsEmpty)
            return false;

        written = name.Length;
        return true;
    }

    /// <summary>Normalizes GLFW's [-1, 1] trigger range into AlvorKit's [0, 1] contract.</summary>
    internal static float NormalizeTrigger(float raw) => Math.Clamp((raw + 1f) * 0.5f, 0f, 1f);
}
