namespace AlvorKit;

/// <summary>Global user gamepad sensitivity, inversion, deadzone, trigger hysteresis, and glyph settings.</summary>
/// <param name="GlyphPreference">Preferred controller glyph family (<see cref="InputGlyphPreference.Auto"/> detects automatically).</param>
/// <param name="Sensitivity">Horizontal and vertical look stick multiplier.</param>
/// <param name="InvertX">Inverts horizontal look stick.</param>
/// <param name="InvertY">Inverts vertical look stick.</param>
/// <param name="LeftStickDeadzone">Left stick inner and outer deadzone radii (X = inner, Y = outer).</param>
/// <param name="RightStickDeadzone">Right stick inner and outer deadzone radii (X = inner, Y = outer).</param>
/// <param name="DeadzoneMode">Radial or axial deadzone geometry.</param>
/// <param name="TriggerThreshold">Analog trigger press (X) and release (Y) hysteresis thresholds in 0..1.</param>
public readonly record struct InputGamepadSettings(
    InputGlyphPreference GlyphPreference,
    Vec2 Sensitivity,
    bool InvertX,
    bool InvertY,
    Vec2 LeftStickDeadzone,
    Vec2 RightStickDeadzone,
    InputDeadzoneMode DeadzoneMode,
    Vec2 TriggerThreshold)
{
    /// <summary>Gets sensible universal gamepad defaults (radial 0.15..0.95 deadzone, 0.35/0.20 trigger hysteresis).</summary>
    public static InputGamepadSettings Default => new(
        InputGlyphPreference.Auto,
        Vec2.One,
        false,
        false,
        new(0.15f, 0.95f),
        new(0.15f, 0.95f),
        InputDeadzoneMode.Radial,
        new(0.35f, 0.20f));
}
