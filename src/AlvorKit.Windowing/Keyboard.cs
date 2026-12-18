namespace AlvorKit;

/// <summary>Reads keyboard state, modifiers, layout key labels, and text input from a window loop.</summary>
public class Keyboard(WindowLoop window)
{
    /// <summary>Gets text input runes entered since the previous tick.</summary>
    public IReadOnlyList<Rune> Text => window.Text.Runes;

    /// <summary>Gets the currently active keyboard modifier flags.</summary>
    public KeyModifiers Modifiers => window.Keyboard.Modifiers;

    /// <summary>Gets the physical keys that transitioned down during the current tick.</summary>
    public ReadOnlySpan<Keys> PressedKeys => window.Keyboard.PressedKeys;

    /// <summary>Gets the physical keys that transitioned up during the current tick.</summary>
    public ReadOnlySpan<Keys> ReleasedKeys => window.Keyboard.ReleasedKeys;

    /// <summary>Returns whether the key is currently down.</summary>
    public bool IsKeyDown(Keys key) => window.Keyboard.IsKeyDown(key);

    /// <summary>Returns whether the key is currently up.</summary>
    public bool IsKeyUp(Keys key) => window.Keyboard.IsKeyUp(key);

    /// <summary>Returns whether the key transitioned to down this tick.</summary>
    public bool IsKeyPressed(Keys key) => window.Keyboard.IsKeyPressed(key);

    /// <summary>Returns whether the key transitioned to up this tick.</summary>
    public bool IsKeyReleased(Keys key) => window.Keyboard.IsKeyReleased(key);

    /// <summary>Returns whether the key pressed or repeated this tick.</summary>
    public bool IsKeyPressedRepeated(Keys key) => window.Keyboard.IsKeyPressedRepeated(key);

    /// <summary>Returns whether the key remained held after a modifier key was released.</summary>
    public bool IsKeyHanging(Keys key) => window.Keyboard.IsKeyHanging(key);

    /// <summary>Writes the localized OS keyboard-layout key label into <paramref name="destination"/>.</summary>
    public bool TryGetKeyName(Keys key, Span<char> destination, out int written) =>
        window.Keyboard.TryGetKeyName(key, destination, out written);

    /// <summary>Finds the physical key that prints <paramref name="character"/> on the active OS keyboard layout.</summary>
    public bool TryFindKeyByLayoutChar(char character, out Keys match) =>
        window.Keyboard.TryFindKeyByLayoutChar(character, out match);
}
