namespace AlvorKit;

/// <summary>Deadzone geometry applied to analog thumbstick vectors.</summary>
public enum InputDeadzoneMode
{
    /// <summary>Circular radial deadzone preserving smooth diagonal deflection.</summary>
    Radial = 0,

    /// <summary>Independent per-axis deadzone.</summary>
    Axial = 1
}
