namespace AlvorKit;

/// <summary>Keyboard input data reported by a host window.</summary>
/// <param name="Key">The physical AlvorKit key identifier (US-QWERTY reference position).</param>
/// <param name="Scancode">Platform-specific hardware scancode, or 0 when synthetic.</param>
/// <param name="Modifiers">Modifier bitmask active when the event occurred.</param>
/// <param name="IsRepeat">Whether the host reported an auto-repeat press.</param>
public readonly record struct WindowKeyEvent(Keys Key, int Scancode, KeyModifiers Modifiers, bool IsRepeat)
{
    /// <summary>Creates a keyboard event without explicit scancode or modifier metadata.</summary>
    public WindowKeyEvent(Keys key, bool isRepeat) : this(key, 0, KeyModifiers.None, isRepeat) { }
}
