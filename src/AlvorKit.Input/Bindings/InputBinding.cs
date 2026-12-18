namespace AlvorKit;

/// <summary>Immutable input binding representing a single chord step, multi-step sequence, or 1D/2D composite.</summary>
public class InputBinding : IEquatable<InputBinding>
{
    private readonly InputBindingKind kind;
    private readonly InputStep[] steps;
    private readonly InputBindingProcessors processors;

    /// <summary>Gets the structural kind of this binding.</summary>
    public InputBindingKind Kind => kind;

    /// <summary>Gets the ordered steps belonging to this binding (1 for Single, 2+ for Sequence, 2 for Axis, 4 for Vec2).</summary>
    public ReadOnlySpan<InputStep> Steps => steps;

    /// <summary>Gets the primary step (or first sequence step) for single/sequence bindings.</summary>
    public InputStep Primary => steps.Length > 0 ? steps[0] : default;

    /// <summary>Gets optional per-binding processing overrides.</summary>
    public InputBindingProcessors Processors => processors;

    /// <summary>Gets whether any step in this binding uses gamepad or raw joystick input.</summary>
    public bool IsGamepad
    {
        get
        {
            for (var i = 0; i < steps.Length; i++)
            {
                if (steps[i].IsGamepad)
                    return true;
            }

            return false;
        }
    }

    /// <summary>Creates a binding from an explicit kind, step list, and processor settings.</summary>
    public InputBinding(InputBindingKind kind, ReadOnlySpan<InputStep> steps, InputBindingProcessors processors)
    {
        if (steps.IsEmpty)
            throw new ArgumentException("An input binding must contain at least one step.", nameof(steps));

        this.kind = kind;
        this.steps = [.. steps];
        this.processors = processors;
    }

    /// <summary>Creates a single-step binding with default processors.</summary>
    public static InputBinding Single(InputStep step) => new(InputBindingKind.Single, [step], InputBindingProcessors.Default);

    /// <summary>Creates a single-step binding with explicit processors.</summary>
    public static InputBinding Single(InputStep step, InputBindingProcessors processors) =>
        new(InputBindingKind.Single, [step], processors);

    /// <summary>Creates a physical key binding.</summary>
    public static InputBinding Key(Keys key) => Single(InputStep.Key(key));

    /// <summary>Creates a physical key chord binding.</summary>
    public static InputBinding Key(Keys key, InputModifierMask modifiers) => Single(InputStep.Key(key, modifiers));

    /// <summary>Creates a layout-resolved character binding (for example <c>Char.Z</c>).</summary>
    public static InputBinding LayoutChar(char character) => Single(InputStep.LayoutChar(character));

    /// <summary>Creates a layout-resolved character chord binding (for example <c>Ctrl+Char.A</c>).</summary>
    public static InputBinding LayoutChar(char character, InputModifierMask modifiers) =>
        Single(InputStep.LayoutChar(character, modifiers));

    /// <summary>Creates a standalone side-agnostic modifier key binding (Shift, Control, Alt, or Super).</summary>
    public static InputBinding Modifier(InputModifierMask modifier) => Single(InputStep.Modifier(modifier));

    /// <summary>Creates a mouse button binding.</summary>
    public static InputBinding Mouse(MouseButton button) => Single(InputStep.Mouse(button));

    /// <summary>Creates a mouse button binding with keyboard modifiers.</summary>
    public static InputBinding Mouse(MouseButton button, InputModifierMask modifiers) => Single(InputStep.Mouse(button, modifiers));

    /// <summary>Creates a mouse wheel up digital impulse binding.</summary>
    public static InputBinding WheelUp() => Single(new(InputSourceKind.MouseWheelUp, 0, InputModifierMask.None, GamepadButtons.None));

    /// <summary>Creates a mouse wheel down digital impulse binding.</summary>
    public static InputBinding WheelDown() => Single(new(InputSourceKind.MouseWheelDown, 0, InputModifierMask.None, GamepadButtons.None));

    /// <summary>Creates a signed vertical mouse wheel axis binding.</summary>
    public static InputBinding WheelY() => Single(new(InputSourceKind.MouseWheelY, 0, InputModifierMask.None, GamepadButtons.None));

    /// <summary>Creates a signed vertical mouse wheel axis binding with keyboard modifiers.</summary>
    public static InputBinding WheelY(InputModifierMask modifiers) =>
        Single(new(InputSourceKind.MouseWheelY, 0, modifiers, GamepadButtons.None));

    /// <summary>Creates a 2D relative mouse delta binding.</summary>
    public static InputBinding MouseDelta() => Single(new(InputSourceKind.MouseDelta, 0, InputModifierMask.None, GamepadButtons.None));

    /// <summary>Creates a gamepad button binding.</summary>
    public static InputBinding Gamepad(GamepadButtons button) => Single(InputStep.Gamepad(button));

    /// <summary>Creates a gamepad button chord binding.</summary>
    public static InputBinding Gamepad(GamepadButtons button, GamepadButtons chordButton) =>
        Single(InputStep.Gamepad(button, chordButton));

    /// <summary>Creates a gamepad trigger-chord button binding.</summary>
    public static InputBinding Gamepad(GamepadButtons button, GamepadTriggerMask chordTriggers) =>
        Single(InputStep.Gamepad(button, chordTriggers));

    /// <summary>Creates a gamepad trigger or axis binding.</summary>
    public static InputBinding GamepadAxis(GamepadAxis axis) => Single(InputStep.GamepadAxis(axis));

    /// <summary>Creates a gamepad trigger-chord axis binding.</summary>
    public static InputBinding GamepadAxis(GamepadAxis axis, GamepadTriggerMask chordTriggers) =>
        Single(InputStep.GamepadAxis(axis).WithChordTriggers(chordTriggers));

    /// <summary>Creates a gamepad 2D thumbstick binding.</summary>
    public static InputBinding Stick(GamepadStick stick) => Single(InputStep.Stick(stick));

    /// <summary>Creates a multi-step key or button sequence binding (for example <c>Ctrl+K, A</c>).</summary>
    public static InputBinding Sequence(params ReadOnlySpan<InputStep> steps)
    {
        if (steps.Length < 2)
            throw new ArgumentException("A sequence binding requires at least two steps.", nameof(steps));

        return new(InputBindingKind.Sequence, steps, InputBindingProcessors.Default);
    }

    /// <summary>Creates a 1D digital axis composite from two steps.</summary>
    public static InputBinding Axis(InputStep negative, InputStep positive) =>
        new(InputBindingKind.AxisComposite, [negative, positive], InputBindingProcessors.Default);

    /// <summary>Creates a 1D digital axis composite from two physical keys.</summary>
    public static InputBinding Axis(Keys negative, Keys positive) => Axis(InputStep.Key(negative), InputStep.Key(positive));

    /// <summary>Creates a 1D digital axis composite from two gamepad buttons.</summary>
    public static InputBinding Axis(GamepadButtons negative, GamepadButtons positive) =>
        Axis(InputStep.Gamepad(negative), InputStep.Gamepad(positive));

    /// <summary>Creates a 2D digital vector composite from four directional steps.</summary>
    public static InputBinding Vec2(InputStep up, InputStep down, InputStep left, InputStep right) =>
        new(InputBindingKind.Vector2Composite, [up, down, left, right], InputBindingProcessors.Default);

    /// <summary>Creates a 2D digital vector composite from four physical keys.</summary>
    public static InputBinding Vec2(Keys up, Keys down, Keys left, Keys right) =>
        Vec2(InputStep.Key(up), InputStep.Key(down), InputStep.Key(left), InputStep.Key(right));

    /// <summary>Creates a 2D digital vector composite from four gamepad buttons.</summary>
    public static InputBinding Vec2(GamepadButtons up, GamepadButtons down, GamepadButtons left, GamepadButtons right) =>
        Vec2(InputStep.Gamepad(up), InputStep.Gamepad(down), InputStep.Gamepad(left), InputStep.Gamepad(right));

    /// <summary>Creates the standard physical WASD 2D movement composite.</summary>
    public static InputBinding Wasd() => Vec2(Keys.W, Keys.S, Keys.A, Keys.D);

    /// <summary>Creates the standard arrow-keys 2D directional composite.</summary>
    public static InputBinding Arrows() => Vec2(Keys.Up, Keys.Down, Keys.Left, Keys.Right);

    /// <summary>Creates the standard gamepad D-pad 2D directional composite.</summary>
    public static InputBinding DPad() =>
        Vec2(GamepadButtons.DPadUp, GamepadButtons.DPadDown, GamepadButtons.DPadLeft, GamepadButtons.DPadRight);

    /// <summary>Returns a copy of this binding with updated processor overrides.</summary>
    public InputBinding WithProcessors(InputBindingProcessors next) => new(kind, steps, next);

    /// <summary>Formats a single or sequence binding into its canonical token string.</summary>
    public string FormatToken() => InputBindingTokenParser.FormatBinding(this);

    /// <inheritdoc />
    public bool Equals(InputBinding? other)
    {
        if (other == null || kind != other.kind || processors != other.processors || steps.Length != other.steps.Length)
            return false;

        for (var i = 0; i < steps.Length; i++)
        {
            if (steps[i] != other.steps[i])
                return false;
        }

        return true;
    }

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is InputBinding other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(kind);
        hash.Add(processors);

        for (var i = 0; i < steps.Length; i++)
            hash.Add(steps[i]);

        return hash.ToHashCode();
    }

    /// <inheritdoc />
    public override string ToString() => FormatToken();
}
