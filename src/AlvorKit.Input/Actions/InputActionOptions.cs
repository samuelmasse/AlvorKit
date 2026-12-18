namespace AlvorKit;

/// <summary>Per-action processing and ergonomics configuration (defaults + user TOML overrides).</summary>
/// <param name="Behavior">Hold or Toggle behavior for digital actions.</param>
/// <param name="ModifierMatch">Whether unrequired keyboard modifiers block or allow matching.</param>
/// <param name="SocdMode">Opposing-direction resolution for 1D and 2D digital composites.</param>
/// <param name="Vector2Mode">Normalized directional or unbounded frame delta evaluation for 2D actions.</param>
/// <param name="Sensitivity">Per-action sensitivity multiplier (default 1).</param>
/// <param name="InvertX">Inverts horizontal axis or 2D X output.</param>
/// <param name="InvertY">Inverts vertical 2D Y output.</param>
/// <param name="TapMaxSeconds">Maximum press duration that qualifies as a tap gesture.</param>
/// <param name="HoldMinSeconds">Minimum press duration that qualifies as a long-hold gesture.</param>
/// <param name="DoubleTapWindowSeconds">Maximum interval between two presses to fire a double-tap gesture.</param>
/// <param name="AllowUnbind">Whether UI rebinding allows clearing all bindings on this action.</param>
public readonly record struct InputActionOptions(
    InputBehaviorMode Behavior,
    InputModifierMatch ModifierMatch,
    InputSocdMode SocdMode,
    InputVector2Mode Vector2Mode,
    float Sensitivity,
    bool InvertX,
    bool InvertY,
    float TapMaxSeconds,
    float HoldMinSeconds,
    float DoubleTapWindowSeconds,
    bool AllowUnbind)
{
    /// <summary>Gets defaults suited to discrete digital shortcuts and UI buttons (exact modifiers).</summary>
    public static InputActionOptions DefaultDigital => new(
        InputBehaviorMode.Hold,
        InputModifierMatch.Exact,
        InputSocdMode.Cancel,
        InputVector2Mode.Normalized,
        1f,
        false,
        false,
        0.25f,
        0.30f,
        0.25f,
        true);

    /// <summary>Gets defaults suited to continuous gameplay holds (permissive modifiers so Shift/Ctrl never block movement).</summary>
    public static InputActionOptions DefaultHold => DefaultDigital with { ModifierMatch = InputModifierMatch.Permissive };

    /// <summary>Gets defaults suited to 1D directional axes.</summary>
    public static InputActionOptions DefaultAxis => DefaultHold;

    /// <summary>Gets defaults suited to normalized 2D movement vectors.</summary>
    public static InputActionOptions DefaultMove => DefaultHold with { Vector2Mode = InputVector2Mode.Normalized };

    /// <summary>Gets defaults suited to 2D look/camera deltas.</summary>
    public static InputActionOptions DefaultLook => DefaultHold with { Vector2Mode = InputVector2Mode.Delta };
}
