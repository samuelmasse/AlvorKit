namespace AlvorKit;

/// <summary>Aggregated user input tuning settings persisted in <c>controls.toml</c>.</summary>
/// <param name="Mouse">Mouse sensitivity and inversion settings.</param>
/// <param name="Gamepad">Gamepad deadzones, trigger thresholds, look sensitivity, and glyph preference.</param>
/// <param name="Timing">Repeat cadence, sequence timeout, and analog look curve settings.</param>
public readonly record struct InputSettings(
    InputMouseSettings Mouse,
    InputGamepadSettings Gamepad,
    InputTimingSettings Timing)
{
    /// <summary>Gets factory default user input settings.</summary>
    public static InputSettings Default => new(InputMouseSettings.Default, InputGamepadSettings.Default, InputTimingSettings.Default);
}
