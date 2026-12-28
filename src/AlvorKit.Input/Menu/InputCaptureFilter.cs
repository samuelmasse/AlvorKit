namespace AlvorKit;

/// <summary>Controls which hardware sources interactive press-to-bind capture accepts.</summary>
[Flags]
public enum InputCaptureFilter
{
    /// <summary>Accept keyboard keys.</summary>
    Keyboard = 1 << 0,

    /// <summary>Accept mouse buttons.</summary>
    Mouse = 1 << 1,

    /// <summary>Accept gamepad buttons, triggers, and sticks.</summary>
    Gamepad = 1 << 2,

    /// <summary>Allow modifier chords (for example <c>Ctrl+S</c>, <c>Ctrl+Mouse.WheelUp</c>, or <c>Pad.LB+Pad.DPadRight</c>).</summary>
    AllowModifiers = 1 << 3,

    /// <summary>Accept mouse wheel up and down directions (with optional modifiers).</summary>
    MouseWheel = 1 << 4,

    /// <summary>Accept unmapped raw joystick buttons, axes, and hats (<c>Joy.*</c>).</summary>
    RawJoystick = 1 << 5,

    /// <summary>Accept native analog bindings (thumbsticks for 2D actions, wheel/axes for 1D actions).</summary>
    Analog = 1 << 6,

    /// <summary>Accept keyboard, mouse buttons, and mouse wheel bindings with modifiers.</summary>
    KeyboardMouse = Keyboard | Mouse | MouseWheel | AllowModifiers,

    /// <summary>Accept mapped gamepad and raw joystick bindings with chord modifiers.</summary>
    GamepadAll = Gamepad | RawJoystick | AllowModifiers,

    /// <summary>Accept keyboard, mouse, mouse wheel, gamepad, and raw joystick bindings with modifiers.</summary>
    All = Keyboard | Mouse | MouseWheel | Gamepad | RawJoystick | AllowModifiers
}
