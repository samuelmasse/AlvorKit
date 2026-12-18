namespace AlvorKit;

/// <summary>Describes one recoverable parse warning encountered while loading a user-edited <c>controls.toml</c>.</summary>
/// <param name="Section">TOML section containing the problem (for example <c>settings</c> or <c>actions.Gameplay</c>).</param>
/// <param name="Key">TOML entry key within the section.</param>
/// <param name="Message">Human-readable description of why the entry or token was skipped.</param>
public readonly record struct InputConfigDiagnostic(string Section, string Key, string Message);
