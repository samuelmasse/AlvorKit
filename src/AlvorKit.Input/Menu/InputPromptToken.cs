namespace AlvorKit;

/// <summary>Structured prompt descriptor for rendering either text labels or custom controller/keycap sprites.</summary>
/// <param name="Device">Device family represented by this prompt.</param>
/// <param name="GlyphStyle">Effective controller glyph family when <see cref="Device"/> is <see cref="InputDeviceKind.Gamepad"/>.</param>
/// <param name="Step">Underlying primary input step.</param>
/// <param name="Label">Localized human-readable label (layout-aware for keyboard, glyph-family-aware for controller).</param>
public readonly record struct InputPromptToken(
    InputDeviceKind Device,
    GamepadGlyphStyle GlyphStyle,
    InputStep Step,
    string Label);
