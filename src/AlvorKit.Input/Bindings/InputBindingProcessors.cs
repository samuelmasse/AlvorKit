namespace AlvorKit;

/// <summary>Optional per-binding processing overrides (scale, invert, deadzone, curve, and modifier matching).</summary>
/// <param name="Scale">Scalar multiplier applied to analog values (default 1).</param>
/// <param name="Invert">Whether to invert the binding's signed axis or Y component.</param>
/// <param name="DeadzoneInner">Optional inner deadzone override (0..1).</param>
/// <param name="DeadzoneOuter">Optional outer deadzone override (0..1).</param>
/// <param name="CurveExponent">Optional response-curve exponent override (for example 2.0 for quadratic look).</param>
/// <param name="ModifierMatch">Optional modifier-matching mode override for this binding.</param>
public readonly record struct InputBindingProcessors(
    float Scale,
    bool Invert,
    float? DeadzoneInner,
    float? DeadzoneOuter,
    float? CurveExponent,
    InputModifierMatch? ModifierMatch)
{
    /// <summary>Gets neutral default processing parameters.</summary>
    public static InputBindingProcessors Default => new(1f, false, null, null, null, null);

    /// <summary>Gets whether all fields match <see cref="Default"/>.</summary>
    public bool IsDefault =>
        Scale == 1f
        && !Invert
        && !DeadzoneInner.HasValue
        && !DeadzoneOuter.HasValue
        && !CurveExponent.HasValue
        && !ModifierMatch.HasValue;
}
