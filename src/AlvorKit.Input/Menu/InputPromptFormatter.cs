namespace AlvorKit;

/// <summary>Formats bound actions into layout-aware keyboard labels, controller glyph names, and dynamic prompt templates.</summary>
public class InputPromptFormatter(InputActions actions)
{
    /// <summary>Formats the primary binding for <paramref name="id"/> matching the active device, or empty when unbound.</summary>
    public string FormatPrimary(InputActionId id) =>
        TryGetPrimaryToken(id, out var token) ? token.Label : string.Empty;

    /// <summary>Formats the primary binding for <paramref name="fullName"/> (<c>Context.Name</c>).</summary>
    public string FormatPrimary(string fullName) =>
        InputActionId.TryParse(fullName, out var id) ? FormatPrimary(id) : string.Empty;

    /// <summary>Resolves a structured prompt token for <paramref name="id"/> matching the active device.</summary>
    public bool TryGetPrimaryToken(InputActionId id, out InputPromptToken token) =>
        TryGetPrimaryToken(id, actions.Devices.ActiveDevice, out token);

    /// <summary>Resolves a structured prompt token for <paramref name="id"/> preferring <paramref name="preferredDevice"/>.</summary>
    public bool TryGetPrimaryToken(InputActionId id, InputDeviceKind preferredDevice, out InputPromptToken token)
    {
        token = default;

        if (!actions.TryGetDefinition(id, out var definition))
            return false;

        var bindings = definition.Bindings;

        if (bindings.IsEmpty)
            return false;

        InputBinding? selected = null;
        var wantGamepad = preferredDevice == InputDeviceKind.Gamepad;

        for (var i = 0; i < bindings.Length; i++)
        {
            if (bindings[i].IsGamepad == wantGamepad)
            {
                selected = bindings[i];
                break;
            }
        }

        selected ??= bindings[0];
        var device = selected.IsGamepad ? InputDeviceKind.Gamepad : InputDeviceKind.KeyboardMouse;
        var glyphStyle = actions.Devices.ResolveGlyphStyle(actions.Settings.Gamepad.GlyphPreference);
        var label = FormatBinding(selected, glyphStyle);
        token = new(device, glyphStyle, selected.Primary, label);
        return true;
    }

    /// <summary>Replaces <c>{Context.Action}</c> placeholders in <paramref name="template"/> with live bound labels.</summary>
    public string FormatTemplate(string template)
    {
        if (string.IsNullOrEmpty(template) || !template.Contains('{'))
            return template;

        var sb = new StringBuilder(template.Length);
        var pos = 0;

        while (pos < template.Length)
        {
            var open = template.IndexOf('{', pos);

            if (open < 0)
            {
                sb.Append(template, pos, template.Length - pos);
                break;
            }

            var close = template.IndexOf('}', open + 1);

            if (close < 0)
            {
                sb.Append(template, pos, template.Length - pos);
                break;
            }

            sb.Append(template, pos, open - pos);
            var key = template[(open + 1)..close];
            var formatted = FormatPrimary(key);
            sb.Append(formatted.Length > 0 ? formatted : "Unbound");
            pos = close + 1;
        }

        return sb.ToString();
    }

    /// <summary>Formats an <see cref="InputBinding"/> into a human-readable label using the current layout and glyph style.</summary>
    public string FormatBinding(InputBinding binding) =>
        FormatBinding(binding, actions.Devices.ResolveGlyphStyle(actions.Settings.Gamepad.GlyphPreference));

    /// <summary>Formats an <see cref="InputBinding"/> using an explicit <paramref name="glyphStyle"/>.</summary>
    public string FormatBinding(InputBinding binding, GamepadGlyphStyle glyphStyle)
    {
        var steps = binding.Steps;

        if (binding.Kind == InputBindingKind.Single)
            return FormatStep(steps[0], glyphStyle);

        if (binding.Kind == InputBindingKind.Sequence)
        {
            var sb = new StringBuilder();

            for (var i = 0; i < steps.Length; i++)
            {
                if (i > 0)
                    sb.Append(", ");

                sb.Append(FormatStep(steps[i], glyphStyle));
            }

            return sb.ToString();
        }

        if (binding.Kind == InputBindingKind.AxisComposite)
            return $"{FormatStep(steps[0], glyphStyle)}/{FormatStep(steps[1], glyphStyle)}";

        return $"{FormatStep(steps[0], glyphStyle)}/{FormatStep(steps[2], glyphStyle)}/{FormatStep(steps[1], glyphStyle)}/{FormatStep(steps[3], glyphStyle)}";
    }

    /// <summary>Formats a single <see cref="InputStep"/> with localized keyboard labels and glyph-aware controller names.</summary>
    public string FormatStep(InputStep step, GamepadGlyphStyle glyphStyle)
    {
        var sb = new StringBuilder();
        AppendModifiers(sb, step.Modifiers);

        if ((step.ChordTriggers & GamepadTriggerMask.Left) != 0)
            sb.Append(FormatGamepadAxis(GamepadAxis.LeftTrigger, glyphStyle)).Append('+');

        if ((step.ChordTriggers & GamepadTriggerMask.Right) != 0)
            sb.Append(FormatGamepadAxis(GamepadAxis.RightTrigger, glyphStyle)).Append('+');

        if (step.ChordButton != GamepadButtons.None)
            sb.Append(FormatGamepadButton(step.ChordButton, glyphStyle)).Append('+');

        sb.Append(FormatSource(step.Source, step.Code, glyphStyle));
        return sb.ToString();
    }

    private string FormatSource(InputSourceKind source, int code, GamepadGlyphStyle glyphStyle) => source switch
    {
        InputSourceKind.Key => FormatKey((Keys)code),
        InputSourceKind.LayoutChar => char.ToUpperInvariant((char)code).ToString(),
        InputSourceKind.ModifierKey => FormatModifierLabel((InputModifierMask)code),
        InputSourceKind.MouseButton => FormatMouseButton((MouseButton)code),
        InputSourceKind.MouseWheelUp => "Wheel Up",
        InputSourceKind.MouseWheelDown => "Wheel Down",
        InputSourceKind.MouseWheelLeft => "Wheel Left",
        InputSourceKind.MouseWheelRight => "Wheel Right",
        InputSourceKind.MouseWheelX => "Wheel X",
        InputSourceKind.MouseWheelY => "Wheel",
        InputSourceKind.MouseDelta => "Mouse",
        InputSourceKind.MouseDeltaX => "Mouse X",
        InputSourceKind.MouseDeltaY => "Mouse Y",
        InputSourceKind.GamepadButton => FormatGamepadButton((GamepadButtons)code, glyphStyle),
        InputSourceKind.GamepadAxis => FormatGamepadAxis((GamepadAxis)code, glyphStyle),
        InputSourceKind.GamepadAxisPositive => FormatGamepadHalfAxis((GamepadAxis)code, true),
        InputSourceKind.GamepadAxisNegative => FormatGamepadHalfAxis((GamepadAxis)code, false),
        InputSourceKind.GamepadStick => code == 0 ? "L-Stick" : "R-Stick",
        InputSourceKind.RawJoystickButton => $"Joy {code + 1}",
        InputSourceKind.RawJoystickAxisPositive => $"Joy Axis {code}+",
        InputSourceKind.RawJoystickAxisNegative => $"Joy Axis {code}-",
        InputSourceKind.RawJoystickHat => $"Joy Hat {code >> 8}",
        _ => string.Empty
    };

    private string FormatKey(Keys key)
    {
        Span<char> buffer = stackalloc char[16];

        if (key is >= Keys.Apostrophe and <= Keys.GraveAccent
            && actions.Keyboard.TryGetKeyName(key, buffer, out var written)
            && written > 0)
        {
            return new string(buffer[..written]).ToUpperInvariant();
        }

        return key switch
        {
            Keys.Space => "Space",
            Keys.Escape => "Esc",
            Keys.Enter => "Enter",
            Keys.KeypadEnter => "Num Enter",
            Keys.Backspace => "Bksp",
            Keys.Tab => "Tab",
            Keys.Delete => "Del",
            Keys.Insert => "Ins",
            Keys.PageUp => "PgUp",
            Keys.PageDown => "PgDn",
            Keys.LeftShift => "LShift",
            Keys.RightShift => "RShift",
            Keys.LeftControl => "LCtrl",
            Keys.RightControl => "RCtrl",
            Keys.LeftAlt => "LAlt",
            Keys.RightAlt => "RAlt",
            Keys.LeftSuper => "LSuper",
            Keys.RightSuper => "RSuper",
            Keys.GraveAccent => "~",
            Keys.Minus => "-",
            Keys.Equal => "=",
            Keys.LeftBracket => "[",
            Keys.RightBracket => "]",
            Keys.Comma => ",",
            Keys.Period => ".",
            Keys.Slash => "/",
            >= Keys.D0 and <= Keys.D9 => ((char)('0' + (key - Keys.D0))).ToString(),
            _ => key.ToString()
        };
    }

    private static string FormatMouseButton(MouseButton button) => button switch
    {
        MouseButton.Left => "LMB",
        MouseButton.Right => "RMB",
        MouseButton.Middle => "MMB",
        _ => $"Mouse{(int)button + 1}"
    };

    private static string FormatGamepadButton(GamepadButtons button, GamepadGlyphStyle style) => (button, style) switch
    {
        (GamepadButtons.A, GamepadGlyphStyle.PlayStation) => "Cross",
        (GamepadButtons.B, GamepadGlyphStyle.PlayStation) => "Circle",
        (GamepadButtons.X, GamepadGlyphStyle.PlayStation) => "Square",
        (GamepadButtons.Y, GamepadGlyphStyle.PlayStation) => "Triangle",
        (GamepadButtons.LeftBumper, GamepadGlyphStyle.PlayStation) => "L1",
        (GamepadButtons.RightBumper, GamepadGlyphStyle.PlayStation) => "R1",
        (GamepadButtons.Back, GamepadGlyphStyle.PlayStation) => "Create",
        (GamepadButtons.Start, GamepadGlyphStyle.PlayStation) => "Options",
        (GamepadButtons.A, GamepadGlyphStyle.Nintendo) => "B",
        (GamepadButtons.B, GamepadGlyphStyle.Nintendo) => "A",
        (GamepadButtons.X, GamepadGlyphStyle.Nintendo) => "Y",
        (GamepadButtons.Y, GamepadGlyphStyle.Nintendo) => "X",
        (GamepadButtons.LeftBumper, GamepadGlyphStyle.Nintendo) => "L",
        (GamepadButtons.RightBumper, GamepadGlyphStyle.Nintendo) => "R",
        (GamepadButtons.Back, GamepadGlyphStyle.Nintendo) => "Minus",
        (GamepadButtons.Start, GamepadGlyphStyle.Nintendo) => "Plus",
        (GamepadButtons.LeftBumper, _) => "LB",
        (GamepadButtons.RightBumper, _) => "RB",
        (GamepadButtons.LeftThumb, GamepadGlyphStyle.PlayStation) => "L3",
        (GamepadButtons.RightThumb, GamepadGlyphStyle.PlayStation) => "R3",
        (GamepadButtons.LeftThumb, _) => "LS",
        (GamepadButtons.RightThumb, _) => "RS",
        (GamepadButtons.DPadUp, _) => "D-Up",
        (GamepadButtons.DPadDown, _) => "D-Down",
        (GamepadButtons.DPadLeft, _) => "D-Left",
        (GamepadButtons.DPadRight, _) => "D-Right",
        _ => InputBindingTokenFormatter.FormatGamepadButton(button)
    };

    private static string FormatGamepadAxis(GamepadAxis axis, GamepadGlyphStyle style) => (axis, style) switch
    {
        (GamepadAxis.LeftTrigger, GamepadGlyphStyle.PlayStation) => "L2",
        (GamepadAxis.RightTrigger, GamepadGlyphStyle.PlayStation) => "R2",
        (GamepadAxis.LeftTrigger, GamepadGlyphStyle.Nintendo) => "ZL",
        (GamepadAxis.RightTrigger, GamepadGlyphStyle.Nintendo) => "ZR",
        (GamepadAxis.LeftTrigger, _) => "LT",
        (GamepadAxis.RightTrigger, _) => "RT",
        (GamepadAxis.LeftX, _) => "L-Stick X",
        (GamepadAxis.LeftY, _) => "L-Stick Y",
        (GamepadAxis.RightX, _) => "R-Stick X",
        (GamepadAxis.RightY, _) => "R-Stick Y",
        _ => axis.ToString()
    };

    private static string FormatGamepadHalfAxis(GamepadAxis axis, bool positive) => (axis, positive) switch
    {
        (GamepadAxis.LeftX, true) => "LS Right",
        (GamepadAxis.LeftX, false) => "LS Left",
        (GamepadAxis.LeftY, true) => "LS Down",
        (GamepadAxis.LeftY, false) => "LS Up",
        (GamepadAxis.RightX, true) => "RS Right",
        (GamepadAxis.RightX, false) => "RS Left",
        (GamepadAxis.RightY, true) => "RS Down",
        (GamepadAxis.RightY, false) => "RS Up",
        _ => axis.ToString()
    };

    private static void AppendModifiers(StringBuilder sb, InputModifierMask mask)
    {
        if ((mask & InputModifierMask.Control) != 0) sb.Append("Ctrl+");
        if ((mask & InputModifierMask.LeftControl) != 0) sb.Append("LCtrl+");
        if ((mask & InputModifierMask.RightControl) != 0) sb.Append("RCtrl+");
        if ((mask & InputModifierMask.Alt) != 0) sb.Append("Alt+");
        if ((mask & InputModifierMask.LeftAlt) != 0) sb.Append("LAlt+");
        if ((mask & InputModifierMask.RightAlt) != 0) sb.Append("RAlt+");
        if ((mask & InputModifierMask.Shift) != 0) sb.Append("Shift+");
        if ((mask & InputModifierMask.LeftShift) != 0) sb.Append("LShift+");
        if ((mask & InputModifierMask.RightShift) != 0) sb.Append("RShift+");
        if ((mask & InputModifierMask.Super) != 0) sb.Append("Super+");
        if ((mask & InputModifierMask.LeftSuper) != 0) sb.Append("LSuper+");
        if ((mask & InputModifierMask.RightSuper) != 0) sb.Append("RSuper+");
    }

    private static string FormatModifierLabel(InputModifierMask mask) => mask switch
    {
        InputModifierMask.Shift => "Shift",
        InputModifierMask.Control => "Ctrl",
        InputModifierMask.Alt => "Alt",
        InputModifierMask.Super => "Super",
        InputModifierMask.LeftShift => "LShift",
        InputModifierMask.RightShift => "RShift",
        InputModifierMask.LeftControl => "LCtrl",
        InputModifierMask.RightControl => "RCtrl",
        InputModifierMask.LeftAlt => "LAlt",
        InputModifierMask.RightAlt => "RAlt",
        InputModifierMask.LeftSuper => "LSuper",
        InputModifierMask.RightSuper => "RSuper",
        _ => string.Empty
    };
}
