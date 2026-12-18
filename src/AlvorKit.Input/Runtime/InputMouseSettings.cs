namespace AlvorKit;

/// <summary>Global user mouse sensitivity and inversion settings.</summary>
/// <param name="Sensitivity">Horizontal and vertical mouse delta scale.</param>
/// <param name="InvertX">Inverts horizontal mouse delta.</param>
/// <param name="InvertY">Inverts vertical mouse delta.</param>
public readonly record struct InputMouseSettings(Vec2 Sensitivity, bool InvertX, bool InvertY)
{
    /// <summary>Gets default mouse settings (1x sensitivity, non-inverted).</summary>
    public static InputMouseSettings Default => new(Vec2.One, false, false);
}
