namespace AlvorKit;

/// <summary>Physical or layout-resolved input source kind referenced by an <see cref="InputStep"/>.</summary>
public enum InputSourceKind
{
    /// <summary>Unbound / empty source.</summary>
    None = 0,

    /// <summary>Physical keyboard key position (<see cref="Keys"/>).</summary>
    Key = 1,

    /// <summary>Layout-resolved printed keyboard character (for example <c>Char.Z</c> or <c>Char.A</c>).</summary>
    LayoutChar = 2,

    /// <summary>Side-agnostic keyboard modifier key as a standalone binding (<see cref="InputModifierMask"/>).</summary>
    ModifierKey = 3,

    /// <summary>Mouse button (<see cref="MouseButton"/>).</summary>
    MouseButton = 4,

    /// <summary>Mouse wheel positive Y impulse.</summary>
    MouseWheelUp = 5,

    /// <summary>Mouse wheel negative Y impulse.</summary>
    MouseWheelDown = 6,

    /// <summary>Mouse wheel negative X impulse.</summary>
    MouseWheelLeft = 7,

    /// <summary>Mouse wheel positive X impulse.</summary>
    MouseWheelRight = 8,

    /// <summary>Signed mouse wheel horizontal delta axis.</summary>
    MouseWheelX = 9,

    /// <summary>Signed mouse wheel vertical delta axis.</summary>
    MouseWheelY = 10,

    /// <summary>2D relative mouse pointer delta.</summary>
    MouseDelta = 11,

    /// <summary>Horizontal relative mouse delta axis.</summary>
    MouseDeltaX = 12,

    /// <summary>Vertical relative mouse delta axis.</summary>
    MouseDeltaY = 13,

    /// <summary>Standard gamepad button (<see cref="GamepadButtons"/>).</summary>
    GamepadButton = 14,

    /// <summary>Signed or trigger gamepad axis (<see cref="GamepadAxis"/>).</summary>
    GamepadAxis = 15,

    /// <summary>Positive half of a gamepad axis treated as digital/0..1.</summary>
    GamepadAxisPositive = 16,

    /// <summary>Negative half of a gamepad axis treated as digital/0..1.</summary>
    GamepadAxisNegative = 17,

    /// <summary>2D gamepad stick (0 = left stick, 1 = right stick).</summary>
    GamepadStick = 18,

    /// <summary>Raw unmapped joystick button index.</summary>
    RawJoystickButton = 19,

    /// <summary>Raw unmapped joystick axis positive half.</summary>
    RawJoystickAxisPositive = 20,

    /// <summary>Raw unmapped joystick axis negative half.</summary>
    RawJoystickAxisNegative = 21,

    /// <summary>Raw unmapped joystick hat direction (high byte = hat index, low byte = bitmask 1=Up,2=Right,4=Down,8=Left).</summary>
    RawJoystickHat = 22
}
