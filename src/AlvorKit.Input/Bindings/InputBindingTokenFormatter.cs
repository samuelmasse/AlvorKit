namespace AlvorKit;

/// <summary>Formats <see cref="InputBinding"/> and <see cref="InputStep"/> values into canonical TOML token strings.</summary>
public static class InputBindingTokenFormatter
{
    /// <summary>Formats an <see cref="InputBinding"/> into its canonical token string.</summary>
    public static string FormatBinding(InputBinding binding)
    {
        var steps = binding.Steps;

        if (binding.Kind == InputBindingKind.Single)
            return FormatStep(steps[0]);

        if (binding.Kind == InputBindingKind.Sequence)
        {
            var sb = new StringBuilder();

            for (var i = 0; i < steps.Length; i++)
            {
                if (i > 0)
                    sb.Append(", ");

                AppendStep(sb, steps[i]);
            }

            return sb.ToString();
        }

        if (binding.Kind == InputBindingKind.AxisComposite)
            return $"Axis({FormatStep(steps[0])}, {FormatStep(steps[1])})";

        return $"Vec2({FormatStep(steps[0])}, {FormatStep(steps[1])}, {FormatStep(steps[2])}, {FormatStep(steps[3])})";
    }

    /// <summary>Formats one <see cref="InputStep"/> into its canonical TOML token string.</summary>
    public static string FormatStep(InputStep step)
    {
        var sb = new StringBuilder();
        AppendStep(sb, step);
        return sb.ToString();
    }

    internal static void AppendStep(StringBuilder sb, InputStep step)
    {
        AppendModifiers(sb, step.Modifiers);

        if ((step.ChordTriggers & GamepadTriggerMask.Left) != 0)
            sb.Append("Pad.LT+");

        if ((step.ChordTriggers & GamepadTriggerMask.Right) != 0)
            sb.Append("Pad.RT+");

        if (step.ChordButton != GamepadButtons.None)
            sb.Append("Pad.").Append(FormatGamepadButton(step.ChordButton)).Append('+');

        AppendSource(sb, step.Source, step.Code);
    }

    internal static string FormatGamepadButton(GamepadButtons button) => button switch
    {
        GamepadButtons.A => "A",
        GamepadButtons.B => "B",
        GamepadButtons.X => "X",
        GamepadButtons.Y => "Y",
        GamepadButtons.LeftBumper => "LB",
        GamepadButtons.RightBumper => "RB",
        GamepadButtons.Back => "Back",
        GamepadButtons.Start => "Start",
        GamepadButtons.Guide => "Guide",
        GamepadButtons.LeftThumb => "L3",
        GamepadButtons.RightThumb => "R3",
        GamepadButtons.DPadUp => "DPadUp",
        GamepadButtons.DPadRight => "DPadRight",
        GamepadButtons.DPadDown => "DPadDown",
        GamepadButtons.DPadLeft => "DPadLeft",
        _ => button.ToString()
    };

    private static void AppendModifiers(StringBuilder sb, InputModifierMask mask)
    {
        if ((mask & InputModifierMask.Control) != 0) sb.Append("Ctrl+");
        if ((mask & InputModifierMask.LeftControl) != 0) sb.Append("LeftCtrl+");
        if ((mask & InputModifierMask.RightControl) != 0) sb.Append("RightCtrl+");
        if ((mask & InputModifierMask.Alt) != 0) sb.Append("Alt+");
        if ((mask & InputModifierMask.LeftAlt) != 0) sb.Append("LeftAlt+");
        if ((mask & InputModifierMask.RightAlt) != 0) sb.Append("RightAlt+");
        if ((mask & InputModifierMask.Shift) != 0) sb.Append("Shift+");
        if ((mask & InputModifierMask.LeftShift) != 0) sb.Append("LeftShift+");
        if ((mask & InputModifierMask.RightShift) != 0) sb.Append("RightShift+");
        if ((mask & InputModifierMask.Super) != 0) sb.Append("Super+");
        if ((mask & InputModifierMask.LeftSuper) != 0) sb.Append("LeftSuper+");
        if ((mask & InputModifierMask.RightSuper) != 0) sb.Append("RightSuper+");
    }

    private static void AppendSource(StringBuilder sb, InputSourceKind source, int code)
    {
        switch (source)
        {
            case InputSourceKind.Key: sb.Append("Key.").Append((Keys)code); break;
            case InputSourceKind.LayoutChar: sb.Append("Char.").Append((char)code); break;
            case InputSourceKind.ModifierKey: sb.Append(FormatSingleModifier((InputModifierMask)code)); break;
            case InputSourceKind.MouseButton: sb.Append("Mouse.").Append(FormatMouseButton((MouseButton)code)); break;
            case InputSourceKind.MouseWheelUp: sb.Append("Mouse.WheelUp"); break;
            case InputSourceKind.MouseWheelDown: sb.Append("Mouse.WheelDown"); break;
            case InputSourceKind.MouseWheelLeft: sb.Append("Mouse.WheelLeft"); break;
            case InputSourceKind.MouseWheelRight: sb.Append("Mouse.WheelRight"); break;
            case InputSourceKind.MouseWheelX: sb.Append("Mouse.WheelX"); break;
            case InputSourceKind.MouseWheelY: sb.Append("Mouse.WheelY"); break;
            case InputSourceKind.MouseDelta: sb.Append("Mouse.Delta"); break;
            case InputSourceKind.MouseDeltaX: sb.Append("Mouse.DeltaX"); break;
            case InputSourceKind.MouseDeltaY: sb.Append("Mouse.DeltaY"); break;
            case InputSourceKind.GamepadButton: sb.Append("Pad.").Append(FormatGamepadButton((GamepadButtons)code)); break;
            case InputSourceKind.GamepadAxis: sb.Append("Pad.").Append(FormatGamepadAxis((GamepadAxis)code)); break;
            case InputSourceKind.GamepadAxisPositive: sb.Append("Pad.").Append(FormatGamepadHalfAxis((GamepadAxis)code, true)); break;
            case InputSourceKind.GamepadAxisNegative: sb.Append("Pad.").Append(FormatGamepadHalfAxis((GamepadAxis)code, false)); break;
            case InputSourceKind.GamepadStick: sb.Append(code == 0 ? "Pad.LeftStick" : "Pad.RightStick"); break;
            case InputSourceKind.RawJoystickButton: sb.Append("Joy.Button").Append(code); break;
            case InputSourceKind.RawJoystickAxisPositive: sb.Append("Joy.Axis").Append(code).Append('+'); break;
            case InputSourceKind.RawJoystickAxisNegative: sb.Append("Joy.Axis").Append(code).Append('-'); break;
            case InputSourceKind.RawJoystickHat: AppendRawHat(sb, code); break;
        }
    }

    private static string FormatSingleModifier(InputModifierMask mask) => mask switch
    {
        InputModifierMask.Shift => "Shift",
        InputModifierMask.Control => "Ctrl",
        InputModifierMask.Alt => "Alt",
        InputModifierMask.Super => "Super",
        InputModifierMask.LeftShift => "LeftShift",
        InputModifierMask.RightShift => "RightShift",
        InputModifierMask.LeftControl => "LeftCtrl",
        InputModifierMask.RightControl => "RightCtrl",
        InputModifierMask.LeftAlt => "LeftAlt",
        InputModifierMask.RightAlt => "RightAlt",
        InputModifierMask.LeftSuper => "LeftSuper",
        InputModifierMask.RightSuper => "RightSuper",
        _ => "None"
    };

    private static string FormatMouseButton(MouseButton button) => button switch
    {
        MouseButton.Left => "Left",
        MouseButton.Right => "Right",
        MouseButton.Middle => "Middle",
        _ => button.ToString()
    };

    private static string FormatGamepadAxis(GamepadAxis axis) => axis switch
    {
        GamepadAxis.LeftX => "LeftStickX",
        GamepadAxis.LeftY => "LeftStickY",
        GamepadAxis.RightX => "RightStickX",
        GamepadAxis.RightY => "RightStickY",
        GamepadAxis.LeftTrigger => "LT",
        GamepadAxis.RightTrigger => "RT",
        _ => axis.ToString()
    };

    private static string FormatGamepadHalfAxis(GamepadAxis axis, bool positive) => (axis, positive) switch
    {
        (GamepadAxis.LeftX, true) => "LeftStickRight",
        (GamepadAxis.LeftX, false) => "LeftStickLeft",
        (GamepadAxis.LeftY, true) => "LeftStickDown",
        (GamepadAxis.LeftY, false) => "LeftStickUp",
        (GamepadAxis.RightX, true) => "RightStickRight",
        (GamepadAxis.RightX, false) => "RightStickLeft",
        (GamepadAxis.RightY, true) => "RightStickDown",
        (GamepadAxis.RightY, false) => "RightStickUp",
        _ => FormatGamepadAxis(axis)
    };

    private static void AppendRawHat(StringBuilder sb, int code)
    {
        var hat = code >> 8;
        var dir = (code & 0xFF) switch { 1 => "Up", 2 => "Right", 4 => "Down", 8 => "Left", _ => "Up" };
        sb.Append("Joy.Hat").Append(hat).Append(dir);
    }
}
