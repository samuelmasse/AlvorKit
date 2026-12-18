namespace AlvorKit;

/// <summary>Descriptive metadata emitted as comments in <c>Controls.toml</c> for one registered action.</summary>
/// <param name="Kind">Action value shape (Digital, Axis, or Vector2).</param>
/// <param name="DisplayName">Human-readable label for the action.</param>
/// <param name="PlayerIndex">Zero-based player owner, or <see cref="InputPlayerRouting.AnyPlayer"/> for shared actions.</param>
/// <param name="Behavior">Hold or Toggle behavior for digital actions.</param>
/// <param name="ModifierMatch">Default modifier matching rule (Exact or Permissive).</param>
/// <param name="IsDelta">Whether a Vector2 action evaluates unbounded look/motion deltas.</param>
/// <param name="NegativeLabel">Optional plain-English label for a 1D axis Negative end (e.g. <c>up</c> or <c>left</c>).</param>
/// <param name="PositiveLabel">Optional plain-English label for a 1D axis Positive end (e.g. <c>down</c> or <c>right</c>).</param>
public readonly record struct InputActionMetadata(
    InputActionKind Kind,
    string DisplayName,
    int PlayerIndex,
    InputBehaviorMode Behavior,
    InputModifierMatch ModifierMatch,
    bool IsDelta,
    string? NegativeLabel,
    string? PositiveLabel);
