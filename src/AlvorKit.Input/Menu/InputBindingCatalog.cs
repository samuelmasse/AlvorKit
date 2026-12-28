namespace AlvorKit;

/// <summary>Static catalog of selectable KBM, controller, chord, analog, and raw joystick inputs for catalog pickers.</summary>
public static class InputBindingCatalog
{
    private static readonly InputCatalogEntry[] KbmDigital = BuildKbmEntries(InputActionKind.Digital);
    private static readonly InputCatalogEntry[] KbmAxis = BuildKbmEntries(InputActionKind.Axis);
    private static readonly InputCatalogEntry[] KbmVector2 = BuildKbmEntries(InputActionKind.Vector2);
    private static readonly InputCatalogEntry[] PadDigital = BuildGamepadEntries(InputActionKind.Digital);
    private static readonly InputCatalogEntry[] PadAxis = BuildGamepadEntries(InputActionKind.Axis);
    private static readonly InputCatalogEntry[] PadVector2 = BuildGamepadEntries(InputActionKind.Vector2);

    /// <summary>Returns selectable catalog entries appropriate for <paramref name="gamepad"/> and <paramref name="kind"/>.</summary>
    public static IReadOnlyList<InputCatalogEntry> GetEntries(bool gamepad, InputActionKind kind) => (gamepad, kind) switch
    {
        (false, InputActionKind.Axis) => KbmAxis,
        (false, InputActionKind.Vector2) => KbmVector2,
        (false, _) => KbmDigital,
        (true, InputActionKind.Axis) => PadAxis,
        (true, InputActionKind.Vector2) => PadVector2,
        (true, _) => PadDigital,
    };

    /// <summary>Returns selectable single-step catalog entries for composite directions and sequence steps.</summary>
    public static IReadOnlyList<InputCatalogEntry> GetStepEntries(bool gamepad) => gamepad ? PadDigital : KbmDigital;

    private static InputCatalogEntry[] BuildKbmEntries(InputActionKind kind)
    {
        var list = new List<InputCatalogEntry>(140);

        if (kind == InputActionKind.Vector2)
        {
            Add(list, "Analog & Presets", "Mouse Look (Delta)", InputBinding.MouseDelta(), false);
            Add(list, "Analog & Presets", "WASD Keys", InputBinding.Wasd(), false);
            Add(list, "Analog & Presets", "Arrow Keys", InputBinding.Arrows(), false);
        }
        else if (kind == InputActionKind.Axis)
        {
            Add(list, "Analog & Wheel", "Mouse Wheel Vertical", InputBinding.WheelY(), false);
            Add(list, "Analog & Wheel", "Mouse Wheel Horizontal", SingleSource(InputSourceKind.MouseWheelX), false);
            Add(list, "Analog & Wheel", "Mouse Horizontal Delta", SingleSource(InputSourceKind.MouseDeltaX), false);
            Add(list, "Analog & Wheel", "Mouse Vertical Delta", SingleSource(InputSourceKind.MouseDeltaY), false);
        }

        AddSpecialKeys(list);
        AddModifierKeys(list);
        AddMouseButtons(list);
        AddFunctionAndLetterKeys(list);
        AddDigitsAndPunctuation(list);
        return [.. list];
    }

    private static InputCatalogEntry[] BuildGamepadEntries(InputActionKind kind)
    {
        var list = new List<InputCatalogEntry>(96);

        if (kind == InputActionKind.Vector2)
        {
            Add(list, "Sticks & D-Pad", "Left Stick", InputBinding.Stick(GamepadStick.Left), true);
            Add(list, "Sticks & D-Pad", "Right Stick", InputBinding.Stick(GamepadStick.Right), true);
            Add(list, "Sticks & D-Pad", "D-Pad (4-Way)", InputBinding.DPad(), true);
        }
        else if (kind == InputActionKind.Axis)
        {
            Add(list, "Analog Axes", "Left Stick X", InputBinding.GamepadAxis(GamepadAxis.LeftX), true);
            Add(list, "Analog Axes", "Left Stick Y", InputBinding.GamepadAxis(GamepadAxis.LeftY), true);
            Add(list, "Analog Axes", "Right Stick X", InputBinding.GamepadAxis(GamepadAxis.RightX), true);
            Add(list, "Analog Axes", "Right Stick Y", InputBinding.GamepadAxis(GamepadAxis.RightY), true);
            Add(list, "Analog Axes", "LT / RT Triggers", InputBinding.Axis(
                InputStep.GamepadAxis(GamepadAxis.LeftTrigger), InputStep.GamepadAxis(GamepadAxis.RightTrigger)), true);
        }

        AddGamepadButtonsAndChords(list);
        AddRawJoystickEntries(list);
        return [.. list];
    }

    private static void AddSpecialKeys(List<InputCatalogEntry> list)
    {
        ReadOnlySpan<(string Label, Keys Key)> specials =
        [
            ("Esc", Keys.Escape), ("Print Screen", Keys.PrintScreen), ("Pause / Break", Keys.Pause),
            ("Tab", Keys.Tab), ("Enter", Keys.Enter), ("Numpad Enter", Keys.KeypadEnter),
            ("Space", Keys.Space), ("Backspace", Keys.Backspace), ("Caps Lock", Keys.CapsLock),
            ("Scroll Lock", Keys.ScrollLock), ("Num Lock", Keys.NumLock), ("Menu Key", Keys.Menu),
            ("Insert", Keys.Insert), ("Delete", Keys.Delete), ("Home", Keys.Home), ("End", Keys.End),
            ("Page Up", Keys.PageUp), ("Page Down", Keys.PageDown),
            ("Up Arrow", Keys.Up), ("Down Arrow", Keys.Down), ("Left Arrow", Keys.Left), ("Right Arrow", Keys.Right),
        ];

        for (var i = 0; i < specials.Length; i++)
            Add(list, "Special Keys", specials[i].Label, InputBinding.Key(specials[i].Key), false);
    }

    private static void AddModifierKeys(List<InputCatalogEntry> list)
    {
        Add(list, "Modifiers", "Ctrl (Either)", InputBinding.Modifier(InputModifierMask.Control), false);
        Add(list, "Modifiers", "Shift (Either)", InputBinding.Modifier(InputModifierMask.Shift), false);
        Add(list, "Modifiers", "Alt (Either)", InputBinding.Modifier(InputModifierMask.Alt), false);
        Add(list, "Modifiers", "Super (Either)", InputBinding.Modifier(InputModifierMask.Super), false);
        Add(list, "Modifiers", "Left Ctrl", InputBinding.Key(Keys.LeftControl), false);
        Add(list, "Modifiers", "Right Ctrl", InputBinding.Key(Keys.RightControl), false);
        Add(list, "Modifiers", "Left Shift", InputBinding.Key(Keys.LeftShift), false);
        Add(list, "Modifiers", "Right Shift", InputBinding.Key(Keys.RightShift), false);
        Add(list, "Modifiers", "Left Alt", InputBinding.Key(Keys.LeftAlt), false);
        Add(list, "Modifiers", "Right Alt", InputBinding.Key(Keys.RightAlt), false);
        Add(list, "Modifiers", "Left Super", InputBinding.Key(Keys.LeftSuper), false);
        Add(list, "Modifiers", "Right Super", InputBinding.Key(Keys.RightSuper), false);
    }

    private static void AddMouseButtons(List<InputCatalogEntry> list)
    {
        Add(list, "Mouse", "Left Click (LMB)", InputBinding.Mouse(MouseButton.Left), false);
        Add(list, "Mouse", "Right Click (RMB)", InputBinding.Mouse(MouseButton.Right), false);
        Add(list, "Mouse", "Middle Click (MMB)", InputBinding.Mouse(MouseButton.Middle), false);
        Add(list, "Mouse", "Mouse 4 (Back)", InputBinding.Mouse(MouseButton.Button4), false);
        Add(list, "Mouse", "Mouse 5 (Forward)", InputBinding.Mouse(MouseButton.Button5), false);
        Add(list, "Mouse", "Wheel Up", InputBinding.WheelUp(), false);
        Add(list, "Mouse", "Wheel Down", InputBinding.WheelDown(), false);
        Add(list, "Mouse", "Wheel Left", SingleSource(InputSourceKind.MouseWheelLeft), false);
        Add(list, "Mouse", "Wheel Right", SingleSource(InputSourceKind.MouseWheelRight), false);
    }

    private static void AddFunctionAndLetterKeys(List<InputCatalogEntry> list)
    {
        for (var i = 0; i < 12; i++)
            Add(list, "Function Keys", $"F{i + 1}", InputBinding.Key(Keys.F1 + i), false);

        for (var i = 0; i < 26; i++)
        {
            var letter = (char)('A' + i);
            Add(list, "Letters (Physical Key.*)", $"{letter} (Physical)", InputBinding.Key(Keys.A + i), false);
        }

        for (var i = 0; i < 26; i++)
        {
            var letter = (char)('A' + i);
            Add(list, "Letters (Printed Char.*)", $"{letter} (Printed)", InputBinding.LayoutChar(letter), false);
        }
    }

    private static void AddDigitsAndPunctuation(List<InputCatalogEntry> list)
    {
        for (var i = 0; i < 10; i++)
            Add(list, "Numbers & Symbols", $"{i}", InputBinding.Key(Keys.D0 + i), false);

        ReadOnlySpan<(string Label, Keys Key)> symbols =
        [
            ("Tilde (`)", Keys.GraveAccent), ("Minus (-)", Keys.Minus), ("Equals (=)", Keys.Equal),
            ("Left Bracket ([)", Keys.LeftBracket), ("Right Bracket (])", Keys.RightBracket),
            ("Backslash (\\)", Keys.Backslash), ("Semicolon (;)", Keys.Semicolon),
            ("Apostrophe (')", Keys.Apostrophe), ("Comma (,)", Keys.Comma),
            ("Period (.)", Keys.Period), ("Slash (/)", Keys.Slash),
            ("Numpad +", Keys.KeypadAdd), ("Numpad -", Keys.KeypadSubtract),
            ("Numpad *", Keys.KeypadMultiply), ("Numpad /", Keys.KeypadDivide),
        ];

        for (var i = 0; i < symbols.Length; i++)
            Add(list, "Numbers & Symbols", symbols[i].Label, InputBinding.Key(symbols[i].Key), false);

        for (var i = 0; i < 10; i++)
            Add(list, "Numpad", $"Numpad {i}", InputBinding.Key(Keys.Keypad0 + i), false);
    }

    private static void AddGamepadButtonsAndChords(List<InputCatalogEntry> list)
    {
        ReadOnlySpan<(string Label, GamepadButtons Btn)> buttons =
        [
            ("A / Cross", GamepadButtons.A), ("B / Circle", GamepadButtons.B),
            ("X / Square", GamepadButtons.X), ("Y / Triangle", GamepadButtons.Y),
            ("LB / L1", GamepadButtons.LeftBumper), ("RB / R1", GamepadButtons.RightBumper),
            ("L3 / Left Stick Click", GamepadButtons.LeftThumb), ("R3 / Right Stick Click", GamepadButtons.RightThumb),
            ("Start / Options", GamepadButtons.Start), ("Back / View", GamepadButtons.Back),
            ("Guide / Home", GamepadButtons.Guide),
            ("D-Pad Up", GamepadButtons.DPadUp), ("D-Pad Down", GamepadButtons.DPadDown),
            ("D-Pad Left", GamepadButtons.DPadLeft), ("D-Pad Right", GamepadButtons.DPadRight),
        ];

        for (var i = 0; i < buttons.Length; i++)
            Add(list, "Buttons", buttons[i].Label, InputBinding.Gamepad(buttons[i].Btn), true);

        Add(list, "Triggers & Stick Directions", "LT / L2", InputBinding.GamepadAxis(GamepadAxis.LeftTrigger), true);
        Add(list, "Triggers & Stick Directions", "RT / R2", InputBinding.GamepadAxis(GamepadAxis.RightTrigger), true);
        AddHalfAxis(list, "L-Stick Up", GamepadAxis.LeftY, false);
        AddHalfAxis(list, "L-Stick Down", GamepadAxis.LeftY, true);
        AddHalfAxis(list, "L-Stick Left", GamepadAxis.LeftX, false);
        AddHalfAxis(list, "L-Stick Right", GamepadAxis.LeftX, true);
        AddHalfAxis(list, "R-Stick Up", GamepadAxis.RightY, false);
        AddHalfAxis(list, "R-Stick Down", GamepadAxis.RightY, true);
        AddHalfAxis(list, "R-Stick Left", GamepadAxis.RightX, false);
        AddHalfAxis(list, "R-Stick Right", GamepadAxis.RightX, true);

        Add(list, "Common Chords", "LB + D-Right", InputBinding.Gamepad(GamepadButtons.DPadRight, GamepadButtons.LeftBumper), true);
        Add(list, "Common Chords", "LB + D-Left", InputBinding.Gamepad(GamepadButtons.DPadLeft, GamepadButtons.LeftBumper), true);
        Add(list, "Common Chords", "LB + D-Up", InputBinding.Gamepad(GamepadButtons.DPadUp, GamepadButtons.LeftBumper), true);
        Add(list, "Common Chords", "LB + D-Down", InputBinding.Gamepad(GamepadButtons.DPadDown, GamepadButtons.LeftBumper), true);
        Add(list, "Common Chords", "LB + A", InputBinding.Gamepad(GamepadButtons.A, GamepadButtons.LeftBumper), true);
        Add(list, "Common Chords", "LB + B", InputBinding.Gamepad(GamepadButtons.B, GamepadButtons.LeftBumper), true);
        Add(list, "Common Chords", "LB + X", InputBinding.Gamepad(GamepadButtons.X, GamepadButtons.LeftBumper), true);
        Add(list, "Common Chords", "LB + Y", InputBinding.Gamepad(GamepadButtons.Y, GamepadButtons.LeftBumper), true);
        Add(list, "Common Chords", "LT + RB", InputBinding.Gamepad(GamepadButtons.RightBumper, GamepadTriggerMask.Left), true);
        Add(list, "Common Chords", "LT + RT", InputBinding.GamepadAxis(GamepadAxis.RightTrigger, GamepadTriggerMask.Left), true);
    }

    private static void AddRawJoystickEntries(List<InputCatalogEntry> list)
    {
        for (var i = 0; i < 16; i++)
            Add(list, "Raw Joystick", $"Joy Button {i + 1}", SingleRaw(InputSourceKind.RawJoystickButton, i), true);

        for (var i = 0; i < 6; i++)
        {
            Add(list, "Raw Joystick", $"Joy Axis {i} +", SingleRaw(InputSourceKind.RawJoystickAxisPositive, i), true);
            Add(list, "Raw Joystick", $"Joy Axis {i} -", SingleRaw(InputSourceKind.RawJoystickAxisNegative, i), true);
        }

        Add(list, "Raw Joystick", "Joy Hat 0 Up", SingleRaw(InputSourceKind.RawJoystickHat, 1), true);
        Add(list, "Raw Joystick", "Joy Hat 0 Right", SingleRaw(InputSourceKind.RawJoystickHat, 2), true);
        Add(list, "Raw Joystick", "Joy Hat 0 Down", SingleRaw(InputSourceKind.RawJoystickHat, 4), true);
        Add(list, "Raw Joystick", "Joy Hat 0 Left", SingleRaw(InputSourceKind.RawJoystickHat, 8), true);
    }

    private static void Add(List<InputCatalogEntry> list, string category, string label, InputBinding binding, bool gamepad) =>
        list.Add(new(category, label, binding.FormatToken(), binding, gamepad));

    private static void AddHalfAxis(List<InputCatalogEntry> list, string label, GamepadAxis axis, bool positive)
    {
        var step = positive ? InputStep.GamepadAxisPositive(axis) : InputStep.GamepadAxisNegative(axis);
        Add(list, "Triggers & Stick Directions", label, InputBinding.Single(step), true);
    }

    private static InputBinding SingleSource(InputSourceKind kind) =>
        InputBinding.Single(new(kind, 0, InputModifierMask.None, GamepadButtons.None));

    private static InputBinding SingleRaw(InputSourceKind kind, int code) =>
        InputBinding.Single(new(kind, code, InputModifierMask.None, GamepadButtons.None));
}
