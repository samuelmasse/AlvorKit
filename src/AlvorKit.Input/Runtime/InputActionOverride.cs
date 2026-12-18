namespace AlvorKit;

/// <summary>Persisted binding list and optional per-action behavior overrides for one action in <c>controls.toml</c>.</summary>
/// <param name="Bindings">Explicit binding list (empty array means intentionally unbound).</param>
/// <param name="Behavior">Optional Hold/Toggle override.</param>
/// <param name="Sensitivity">Optional sensitivity multiplier override.</param>
/// <param name="InvertX">Optional X-axis inversion override.</param>
/// <param name="InvertY">Optional Y-axis inversion override.</param>
/// <param name="HoldMinSeconds">Optional long-hold threshold override.</param>
public readonly record struct InputActionOverride(
    InputBinding[] Bindings,
    InputBehaviorMode? Behavior,
    float? Sensitivity,
    bool? InvertX,
    bool? InvertY,
    float? HoldMinSeconds);
