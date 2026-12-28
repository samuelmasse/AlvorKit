namespace AlvorKit;

/// <summary>Records the resolved value and winning source layer for a single configuration property.</summary>
public record ConfigValueOrigin(
    string ConfigType,
    string Key,
    string ValueDisplay,
    string Source);
