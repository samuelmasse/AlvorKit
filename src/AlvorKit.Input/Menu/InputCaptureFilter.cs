namespace AlvorKit;

/// <summary>Controls which hardware sources interactive press-to-bind capture accepts.</summary>
[Flags]
public enum InputCaptureFilter
{
    /// <summary>Accept keyboard keys.</summary>
    Keyboard = 1 << 0,

    /// <summary>Accept mouse buttons and mouse wheel directions.</summary>
    Mouse = 1 << 1,

    /// <summary>Accept gamepad buttons, triggers, and sticks.</summary>
    Gamepad = 1 << 2,

    /// <summary>Allow modifier chords (for example <c>Ctrl+S</c> or <c>Shift+Mouse.Left</c>).</summary>
    AllowModifiers = 1 << 3,

    /// <summary>Accept keyboard and mouse bindings with modifiers.</summary>
    KeyboardMouse = Keyboard | Mouse | AllowModifiers,

    /// <summary>Accept keyboard, mouse, and gamepad bindings with modifiers.</summary>
    All = Keyboard | Mouse | Gamepad | AllowModifiers
}
