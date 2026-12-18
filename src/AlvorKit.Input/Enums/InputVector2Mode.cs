namespace AlvorKit;

/// <summary>Evaluation mode for a 2D vector input action.</summary>
public enum InputVector2Mode
{
    /// <summary>Directional input clamped to unit length (for example movement sticks and WASD).</summary>
    Normalized = 0,

    /// <summary>Unbounded frame delta input (for example mouse look and camera panning).</summary>
    Delta = 1
}
