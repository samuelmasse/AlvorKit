namespace AlvorKit;

/// <summary>Parses and formats canonical input binding token strings (keys, chars, chords, sequences, mouse, gamepad, joystick).</summary>
public static class InputBindingTokenParser
{
    /// <summary>Parses a single-step or comma-separated multi-step sequence token into an <see cref="InputBinding"/>.</summary>
    public static bool TryParse(string text, [NotNullWhen(true)] out InputBinding? binding)
    {
        binding = null;

        if (string.IsNullOrWhiteSpace(text))
            return false;

        var parts = text.Split(',');

        if (parts.Length == 1)
        {
            if (!TryParseStep(parts[0], out var single))
                return false;

            binding = InputBinding.Single(single);
            return true;
        }

        var steps = new InputStep[parts.Length];

        for (var i = 0; i < parts.Length; i++)
        {
            if (!TryParseStep(parts[i], out steps[i]))
                return false;
        }

        binding = InputBinding.Sequence(steps);
        return true;
    }

    /// <summary>Parses one chord step token such as <c>Ctrl+Shift+Key.D1</c>, <c>Char.Z</c>, <c>Mouse.Left</c>, or <c>Pad.A</c>.</summary>
    public static bool TryParseStep(string text, out InputStep step)
    {
        step = default;

        if (string.IsNullOrWhiteSpace(text))
            return false;

        var trimmed = text.Trim();
        var segments = SplitChordSegments(trimmed);
        var modifiers = InputModifierMask.None;
        var chordButton = GamepadButtons.None;

        if (segments.Count == 1 && TryParseModifier(segments[0], out var standaloneMod))
        {
            step = InputStep.Modifier(standaloneMod);
            return true;
        }

        for (var i = 0; i < segments.Count - 1; i++)
        {
            var token = segments[i];

            if (TryParseModifier(token, out var mod))
                modifiers |= mod;
            else if (TryParseGamepadButton(token, out var padButton))
                chordButton |= padButton;
            else return false;
        }

        var tail = segments[^1];

        if (!TryParseSource(tail, out var source, out var code))
            return false;

        step = new(source, code, modifiers, chordButton);
        return true;
    }

    private static List<string> SplitChordSegments(string text)
    {
        var list = new List<string>();
        var start = 0;

        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] != '+' || i == text.Length - 1)
                continue;

            list.Add(text[start..i].Trim());
            start = i + 1;
        }

        list.Add(text[start..].Trim());
        return list;
    }

    /// <summary>Formats an <see cref="InputBinding"/> into its canonical string form.</summary>
    public static string FormatBinding(InputBinding binding) => InputBindingTokenFormatter.FormatBinding(binding);

    /// <summary>Formats one <see cref="InputStep"/> into its canonical TOML token string.</summary>
    public static string FormatStep(InputStep step) => InputBindingTokenFormatter.FormatStep(step);

    private static bool TryParseSource(string token, out InputSourceKind source, out int code)
    {
        source = InputSourceKind.None;
        code = 0;

        if (token.StartsWith("Key.", StringComparison.OrdinalIgnoreCase))
        {
            if (!Enum.TryParse<Keys>(token[4..], true, out var key) || key == Keys.Unknown)
                return false;

            source = InputSourceKind.Key;
            code = (int)key;
            return true;
        }

        if (token.StartsWith("Char.", StringComparison.OrdinalIgnoreCase))
        {
            var payload = token[5..];

            if (payload.Length != 1 || char.IsControl(payload[0]))
                return false;

            source = InputSourceKind.LayoutChar;
            code = char.ToUpperInvariant(payload[0]);
            return true;
        }

        if (token.StartsWith("Mouse.", StringComparison.OrdinalIgnoreCase))
            return TryParseMouseSource(token[6..], out source, out code);

        if (token.StartsWith("Pad.", StringComparison.OrdinalIgnoreCase))
            return TryParseGamepadSource(token[4..], out source, out code);

        if (token.StartsWith("Joy.", StringComparison.OrdinalIgnoreCase))
            return TryParseRawJoystickSource(token[4..], out source, out code);

        return false;
    }

    private static bool TryParseMouseSource(string name, out InputSourceKind source, out int code)
    {
        code = 0;

        if (name.Equals("WheelUp", StringComparison.OrdinalIgnoreCase)) { source = InputSourceKind.MouseWheelUp; return true; }
        if (name.Equals("WheelDown", StringComparison.OrdinalIgnoreCase)) { source = InputSourceKind.MouseWheelDown; return true; }
        if (name.Equals("WheelLeft", StringComparison.OrdinalIgnoreCase)) { source = InputSourceKind.MouseWheelLeft; return true; }
        if (name.Equals("WheelRight", StringComparison.OrdinalIgnoreCase)) { source = InputSourceKind.MouseWheelRight; return true; }
        if (name.Equals("WheelX", StringComparison.OrdinalIgnoreCase)) { source = InputSourceKind.MouseWheelX; return true; }
        if (name.Equals("WheelY", StringComparison.OrdinalIgnoreCase)) { source = InputSourceKind.MouseWheelY; return true; }
        if (name.Equals("Delta", StringComparison.OrdinalIgnoreCase)) { source = InputSourceKind.MouseDelta; return true; }
        if (name.Equals("DeltaX", StringComparison.OrdinalIgnoreCase)) { source = InputSourceKind.MouseDeltaX; return true; }
        if (name.Equals("DeltaY", StringComparison.OrdinalIgnoreCase)) { source = InputSourceKind.MouseDeltaY; return true; }

        if (Enum.TryParse<MouseButton>(name, true, out var button))
        {
            source = InputSourceKind.MouseButton;
            code = (int)button;
            return true;
        }

        source = InputSourceKind.None;
        return false;
    }

    private static bool TryParseGamepadSource(string name, out InputSourceKind source, out int code)
    {
        code = 0;

        if (name.Equals("LeftStick", StringComparison.OrdinalIgnoreCase)) { source = InputSourceKind.GamepadStick; code = 0; return true; }
        if (name.Equals("RightStick", StringComparison.OrdinalIgnoreCase)) { source = InputSourceKind.GamepadStick; code = 1; return true; }
        if (name.Equals("LeftStickX", StringComparison.OrdinalIgnoreCase)) { source = InputSourceKind.GamepadAxis; code = (int)GamepadAxis.LeftX; return true; }
        if (name.Equals("LeftStickY", StringComparison.OrdinalIgnoreCase)) { source = InputSourceKind.GamepadAxis; code = (int)GamepadAxis.LeftY; return true; }
        if (name.Equals("RightStickX", StringComparison.OrdinalIgnoreCase)) { source = InputSourceKind.GamepadAxis; code = (int)GamepadAxis.RightX; return true; }
        if (name.Equals("RightStickY", StringComparison.OrdinalIgnoreCase)) { source = InputSourceKind.GamepadAxis; code = (int)GamepadAxis.RightY; return true; }
        if (name.Equals("LT", StringComparison.OrdinalIgnoreCase) || name.Equals("LeftTrigger", StringComparison.OrdinalIgnoreCase)) { source = InputSourceKind.GamepadAxis; code = (int)GamepadAxis.LeftTrigger; return true; }
        if (name.Equals("RT", StringComparison.OrdinalIgnoreCase) || name.Equals("RightTrigger", StringComparison.OrdinalIgnoreCase)) { source = InputSourceKind.GamepadAxis; code = (int)GamepadAxis.RightTrigger; return true; }
        if (name.Equals("LeftStickRight", StringComparison.OrdinalIgnoreCase)) { source = InputSourceKind.GamepadAxisPositive; code = (int)GamepadAxis.LeftX; return true; }
        if (name.Equals("LeftStickLeft", StringComparison.OrdinalIgnoreCase)) { source = InputSourceKind.GamepadAxisNegative; code = (int)GamepadAxis.LeftX; return true; }
        if (name.Equals("LeftStickDown", StringComparison.OrdinalIgnoreCase)) { source = InputSourceKind.GamepadAxisPositive; code = (int)GamepadAxis.LeftY; return true; }
        if (name.Equals("LeftStickUp", StringComparison.OrdinalIgnoreCase)) { source = InputSourceKind.GamepadAxisNegative; code = (int)GamepadAxis.LeftY; return true; }
        if (name.Equals("RightStickRight", StringComparison.OrdinalIgnoreCase)) { source = InputSourceKind.GamepadAxisPositive; code = (int)GamepadAxis.RightX; return true; }
        if (name.Equals("RightStickLeft", StringComparison.OrdinalIgnoreCase)) { source = InputSourceKind.GamepadAxisNegative; code = (int)GamepadAxis.RightX; return true; }
        if (name.Equals("RightStickDown", StringComparison.OrdinalIgnoreCase)) { source = InputSourceKind.GamepadAxisPositive; code = (int)GamepadAxis.RightY; return true; }
        if (name.Equals("RightStickUp", StringComparison.OrdinalIgnoreCase)) { source = InputSourceKind.GamepadAxisNegative; code = (int)GamepadAxis.RightY; return true; }

        if (TryParseGamepadButton("Pad." + name, out var button))
        {
            source = InputSourceKind.GamepadButton;
            code = (int)button;
            return true;
        }

        source = InputSourceKind.None;
        return false;
    }

    private static bool TryParseRawJoystickSource(string name, out InputSourceKind source, out int code)
    {
        source = InputSourceKind.None;
        code = 0;

        if (name.StartsWith("Button", StringComparison.OrdinalIgnoreCase)
            && int.TryParse(name[6..], NumberStyles.None, CultureInfo.InvariantCulture, out var btn) && btn >= 0)
        {
            source = InputSourceKind.RawJoystickButton;
            code = btn;
            return true;
        }

        if (name.StartsWith("Axis", StringComparison.OrdinalIgnoreCase) && name.Length >= 6)
        {
            var sign = name[^1];

            if ((sign == '+' || sign == '-')
                && int.TryParse(name[4..^1], NumberStyles.None, CultureInfo.InvariantCulture, out var axis) && axis >= 0)
            {
                source = sign == '+' ? InputSourceKind.RawJoystickAxisPositive : InputSourceKind.RawJoystickAxisNegative;
                code = axis;
                return true;
            }
        }

        if (name.StartsWith("Hat", StringComparison.OrdinalIgnoreCase) && name.Length >= 5)
        {
            var dirStart = 3;

            while (dirStart < name.Length && char.IsDigit(name[dirStart]))
                dirStart++;

            if (dirStart > 3 && int.TryParse(name[3..dirStart], NumberStyles.None, CultureInfo.InvariantCulture, out var hat))
            {
                var dirMask = name[dirStart..].ToUpperInvariant() switch
                {
                    "UP" => 1,
                    "RIGHT" => 2,
                    "DOWN" => 4,
                    "LEFT" => 8,
                    _ => 0
                };

                if (dirMask != 0)
                {
                    source = InputSourceKind.RawJoystickHat;
                    code = (hat << 8) | dirMask;
                    return true;
                }
            }
        }

        return false;
    }

    private static bool TryParseModifier(string token, out InputModifierMask mask)
    {
        mask = token.ToUpperInvariant() switch
        {
            "SHIFT" => InputModifierMask.Shift,
            "CTRL" or "CONTROL" => InputModifierMask.Control,
            "ALT" => InputModifierMask.Alt,
            "SUPER" or "META" or "CMD" or "WIN" => InputModifierMask.Super,
            "LEFTSHIFT" or "LSHIFT" => InputModifierMask.LeftShift,
            "RIGHTSHIFT" or "RSHIFT" => InputModifierMask.RightShift,
            "LEFTCTRL" or "LEFTCONTROL" or "LCTRL" => InputModifierMask.LeftControl,
            "RIGHTCTRL" or "RIGHTCONTROL" or "RCTRL" => InputModifierMask.RightControl,
            "LEFTALT" or "LALT" => InputModifierMask.LeftAlt,
            "RIGHTALT" or "RALT" => InputModifierMask.RightAlt,
            "LEFTSUPER" or "LSUPER" => InputModifierMask.LeftSuper,
            "RIGHTSUPER" or "RSUPER" => InputModifierMask.RightSuper,
            _ => InputModifierMask.None
        };
        return mask != InputModifierMask.None;
    }

    private static bool TryParseGamepadButton(string token, out GamepadButtons button)
    {
        button = GamepadButtons.None;

        if (!token.StartsWith("Pad.", StringComparison.OrdinalIgnoreCase))
            return false;

        var name = token[4..];
        button = name.ToUpperInvariant() switch
        {
            "A" or "CROSS" => GamepadButtons.A,
            "B" or "CIRCLE" => GamepadButtons.B,
            "X" or "SQUARE" => GamepadButtons.X,
            "Y" or "TRIANGLE" => GamepadButtons.Y,
            "LB" or "L1" or "LEFTBUMPER" => GamepadButtons.LeftBumper,
            "RB" or "R1" or "RIGHTBUMPER" => GamepadButtons.RightBumper,
            "BACK" or "VIEW" or "SELECT" or "SHARE" => GamepadButtons.Back,
            "START" or "MENU" or "OPTIONS" => GamepadButtons.Start,
            "GUIDE" or "HOME" => GamepadButtons.Guide,
            "L3" or "LEFTTHUMB" => GamepadButtons.LeftThumb,
            "R3" or "RIGHTTHUMB" => GamepadButtons.RightThumb,
            "DPADUP" => GamepadButtons.DPadUp,
            "DPADRIGHT" => GamepadButtons.DPadRight,
            "DPADDOWN" => GamepadButtons.DPadDown,
            "DPADLEFT" => GamepadButtons.DPadLeft,
            _ => GamepadButtons.None
        };
        return button != GamepadButtons.None;
    }
}
