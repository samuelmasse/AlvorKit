namespace AlvorKit;

/// <summary>One chord step referencing a single hardware or layout source with optional keyboard or gamepad modifiers.</summary>
/// <param name="Source">Source kind (physical key, layout character, mouse button, gamepad button/axis/stick, etc.).</param>
/// <param name="Code">Encoded source identifier (cast enum value, UTF-16 char, stick index, or raw joystick index).</param>
/// <param name="Modifiers">Required keyboard modifiers for this step.</param>
/// <param name="ChordButton">Optional gamepad button that must be held simultaneously with this step.</param>
/// <param name="ChordTriggers">Optional gamepad triggers that must be held simultaneously with this step.</param>
public readonly record struct InputStep(
    InputSourceKind Source,
    int Code,
    InputModifierMask Modifiers,
    GamepadButtons ChordButton,
    GamepadTriggerMask ChordTriggers)
{
    /// <summary>Creates an input step without gamepad trigger chords.</summary>
    public InputStep(InputSourceKind source, int code, InputModifierMask modifiers, GamepadButtons chordButton)
        : this(source, code, modifiers, chordButton, GamepadTriggerMask.None)
    {
    }
    /// <summary>Gets whether this step has no source.</summary>
    public bool IsEmpty => Source == InputSourceKind.None;

    /// <summary>Gets whether this step reads keyboard input.</summary>
    public bool IsKeyboard => Source is InputSourceKind.Key or InputSourceKind.LayoutChar or InputSourceKind.ModifierKey;

    /// <summary>Gets whether this step reads mouse input.</summary>
    public bool IsMouse => Source is InputSourceKind.MouseButton
        or InputSourceKind.MouseWheelUp or InputSourceKind.MouseWheelDown
        or InputSourceKind.MouseWheelLeft or InputSourceKind.MouseWheelRight
        or InputSourceKind.MouseWheelX or InputSourceKind.MouseWheelY
        or InputSourceKind.MouseDelta or InputSourceKind.MouseDeltaX or InputSourceKind.MouseDeltaY;

    /// <summary>Gets whether this step reads gamepad or raw joystick input.</summary>
    public bool IsGamepad => Source is InputSourceKind.GamepadButton
        or InputSourceKind.GamepadAxis or InputSourceKind.GamepadAxisPositive or InputSourceKind.GamepadAxisNegative
        or InputSourceKind.GamepadStick
        or InputSourceKind.RawJoystickButton or InputSourceKind.RawJoystickAxisPositive
        or InputSourceKind.RawJoystickAxisNegative or InputSourceKind.RawJoystickHat;

    /// <summary>Gets the number of modifier constraints used to prioritize more specific chords over plain inputs.</summary>
    public int Specificity =>
        BitOperations.PopCount((uint)Modifiers)
        + BitOperations.PopCount((uint)ChordButton)
        + BitOperations.PopCount((uint)ChordTriggers);

    /// <summary>Creates a physical keyboard key step.</summary>
    public static InputStep Key(Keys key) => new(InputSourceKind.Key, (int)key, InputModifierMask.None, GamepadButtons.None);

    /// <summary>Creates a physical keyboard key step with required modifiers.</summary>
    public static InputStep Key(Keys key, InputModifierMask modifiers) =>
        new(InputSourceKind.Key, (int)key, modifiers, GamepadButtons.None);

    /// <summary>Creates a layout-resolved character step (for example <c>Char.Z</c> or <c>Ctrl+Char.A</c>).</summary>
    public static InputStep LayoutChar(char character) =>
        new(InputSourceKind.LayoutChar, char.ToUpperInvariant(character), InputModifierMask.None, GamepadButtons.None);

    /// <summary>Creates a layout-resolved character step with required modifiers.</summary>
    public static InputStep LayoutChar(char character, InputModifierMask modifiers) =>
        new(InputSourceKind.LayoutChar, char.ToUpperInvariant(character), modifiers, GamepadButtons.None);

    /// <summary>Creates a standalone side-agnostic modifier key step (Shift, Control, Alt, or Super).</summary>
    public static InputStep Modifier(InputModifierMask modifier) =>
        new(InputSourceKind.ModifierKey, (int)modifier, InputModifierMask.None, GamepadButtons.None);

    /// <summary>Creates a mouse button step.</summary>
    public static InputStep Mouse(MouseButton button) =>
        new(InputSourceKind.MouseButton, (int)button, InputModifierMask.None, GamepadButtons.None);

    /// <summary>Creates a mouse button step with required keyboard modifiers.</summary>
    public static InputStep Mouse(MouseButton button, InputModifierMask modifiers) =>
        new(InputSourceKind.MouseButton, (int)button, modifiers, GamepadButtons.None);

    /// <summary>Creates a gamepad button step.</summary>
    public static InputStep Gamepad(GamepadButtons button) =>
        new(InputSourceKind.GamepadButton, (int)button, InputModifierMask.None, GamepadButtons.None);

    /// <summary>Creates a gamepad button chord step (requiring <paramref name="chordButton"/> held simultaneously).</summary>
    public static InputStep Gamepad(GamepadButtons button, GamepadButtons chordButton) =>
        new(InputSourceKind.GamepadButton, (int)button, InputModifierMask.None, chordButton, GamepadTriggerMask.None);

    /// <summary>Creates a gamepad button chord step (requiring <paramref name="chordTriggers"/> held simultaneously).</summary>
    public static InputStep Gamepad(GamepadButtons button, GamepadTriggerMask chordTriggers) =>
        new(InputSourceKind.GamepadButton, (int)button, InputModifierMask.None, GamepadButtons.None, chordTriggers);

    /// <summary>Creates a gamepad axis step.</summary>
    public static InputStep GamepadAxis(GamepadAxis axis) =>
        new(InputSourceKind.GamepadAxis, (int)axis, InputModifierMask.None, GamepadButtons.None, GamepadTriggerMask.None);

    /// <summary>Creates a positive half-axis gamepad step (for example <c>Pad.LeftStickRight</c> or <c>Pad.LeftStickDown</c>).</summary>
    public static InputStep GamepadAxisPositive(GamepadAxis axis) =>
        new(InputSourceKind.GamepadAxisPositive, (int)axis, InputModifierMask.None, GamepadButtons.None, GamepadTriggerMask.None);

    /// <summary>Creates a negative half-axis gamepad step (for example <c>Pad.LeftStickLeft</c> or <c>Pad.LeftStickUp</c>).</summary>
    public static InputStep GamepadAxisNegative(GamepadAxis axis) =>
        new(InputSourceKind.GamepadAxisNegative, (int)axis, InputModifierMask.None, GamepadButtons.None, GamepadTriggerMask.None);

    /// <summary>Creates a gamepad 2D stick step.</summary>
    public static InputStep Stick(GamepadStick stick) =>
        new(InputSourceKind.GamepadStick, (int)stick, InputModifierMask.None, GamepadButtons.None, GamepadTriggerMask.None);

    /// <summary>Returns a copy of this step with updated keyboard modifiers.</summary>
    public InputStep WithModifiers(InputModifierMask modifiers) => this with { Modifiers = modifiers };

    /// <summary>Returns a copy of this step with a gamepad chord button.</summary>
    public InputStep WithChordButton(GamepadButtons chordButton) => this with { ChordButton = chordButton };

    /// <summary>Returns a copy of this step with gamepad chord triggers.</summary>
    public InputStep WithChordTriggers(GamepadTriggerMask chordTriggers) => this with { ChordTriggers = chordTriggers };

    /// <summary>Formats this step into its canonical TOML token representation.</summary>
    public string FormatToken() => InputBindingTokenParser.FormatStep(this);
}
