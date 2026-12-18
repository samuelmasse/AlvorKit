namespace AlvorKit;

/// <summary>Structural form of an <see cref="InputBinding"/>.</summary>
public enum InputBindingKind
{
    /// <summary>Single chord step (key, layout character, modifier, mouse, gamepad, or raw joystick).</summary>
    Single = 0,

    /// <summary>Ordered multi-step key or button sequence (for example <c>Ctrl+Key.K, Key.A</c>).</summary>
    Sequence = 1,

    /// <summary>1D digital composite combining a negative step and a positive step.</summary>
    AxisComposite = 2,

    /// <summary>2D digital composite combining up, down, left, and right steps.</summary>
    Vector2Composite = 3
}
