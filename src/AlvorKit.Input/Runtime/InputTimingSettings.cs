namespace AlvorKit;

/// <summary>Global repeat cadence, multi-step sequence timeout, and gamepad look-rate settings.</summary>
/// <param name="RepeatDelay">Initial hold delay in seconds before synthesized button/axis repeat starts.</param>
/// <param name="RepeatInterval">Interval in seconds between synthesized repeat ticks.</param>
/// <param name="SequenceTimeout">Maximum seconds allowed between steps of a multi-step key sequence (for example <c>Ctrl+K, A</c>).</param>
/// <param name="GamepadLookCurve">Response-curve exponent applied to analog look sticks (1 = linear, 2 = quadratic).</param>
/// <param name="GamepadLookSpeed">Base delta units per second produced by full look-stick deflection before sensitivity scaling.</param>
public readonly record struct InputTimingSettings(
    float RepeatDelay,
    float RepeatInterval,
    float SequenceTimeout,
    float GamepadLookCurve,
    float GamepadLookSpeed)
{
    /// <summary>Gets default repeat, sequence, and look-stick timing settings.</summary>
    public static InputTimingSettings Default => new(0.36f, 0.13f, 1.5f, 2.0f, 360f);
}
