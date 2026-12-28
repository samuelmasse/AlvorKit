namespace AlvorKit;

/// <summary>Represents one selectable input entry in <see cref="InputBindingCatalog"/>.</summary>
/// <param name="Category">Human-readable group heading (for example <c>Special Keys</c>, <c>Mouse</c>, or <c>Raw Joystick</c>).</param>
/// <param name="Label">Concise player-facing display label.</param>
/// <param name="Token">Canonical <c>Controls.toml</c> token string.</param>
/// <param name="Binding">Ready-to-assign binding value.</param>
/// <param name="IsGamepad">Whether this entry belongs to the controller/joystick catalog.</param>
public readonly record struct InputCatalogEntry(
    string Category,
    string Label,
    string Token,
    InputBinding Binding,
    bool IsGamepad);
