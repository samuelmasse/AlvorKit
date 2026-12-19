namespace AlvorKit;

/// <summary>Reads mouse button, wheel, cursor, and motion state from a window loop.</summary>
/// <param name="window">The window loop that owns the mouse state.</param>
/// <param name="main">The button used by main-button convenience methods.</param>
/// <param name="secondary">The button used by secondary-button convenience methods.</param>
public class Mouse(WindowLoop window, MouseButton main, MouseButton secondary)
{
    /// <summary>Creates a mouse reader using left as main and right as secondary.</summary>
    public Mouse(WindowLoop window) : this(window, MouseButton.Left, MouseButton.Right) { }

    /// <summary>Gets the primary mouse button used by convenience methods.</summary>
    public MouseButton Main => main;

    /// <summary>Gets the secondary mouse button used by convenience methods.</summary>
    public MouseButton Secondary => secondary;

    /// <summary>Gets the requested cursor capture and visibility mode.</summary>
    public CursorMode CursorMode => window.Mouse.CursorMode;

    /// <summary>Gets whether pointer capture is actively engaged on the host window.</summary>
    public bool IsCursorCaptured => window.Mouse.IsCursorCaptured;

    /// <summary>Gets the cursor position in window coordinates.</summary>
    public Vec2 Position => window.MousePosition.Position;

    /// <summary>Gets the tracked cursor delta for the current update.</summary>
    public Vec2 Delta => window.MousePosition.Delta;

    /// <summary>Gets the mouse wheel offset for the current tick.</summary>
    public Vec2 Wheel => window.Mouse.Wheel;

    /// <summary>Gets whether cursor delta tracking is active.</summary>
    public bool Track => window.MousePosition.Track;

    /// <summary>Gets the buttons that transitioned down during the current tick.</summary>
    public ReadOnlySpan<MouseButton> PressedButtons => window.Mouse.PressedButtons;

    /// <summary>Gets the buttons that transitioned up during the current tick.</summary>
    public ReadOnlySpan<MouseButton> ReleasedButtons => window.Mouse.ReleasedButtons;

    /// <summary>Gets or sets the requested visual cursor shape.</summary>
    public CursorShape CursorShape
    {
        get => window.Mouse.CursorShape;
        set => window.Mouse.CursorShape = value;
    }

    /// <summary>Returns whether a mouse button is currently down.</summary>
    public bool IsButtonDown(MouseButton button) => window.Mouse.IsButtonDown(button);

    /// <summary>Returns whether a mouse button is currently up.</summary>
    public bool IsButtonUp(MouseButton button) => window.Mouse.IsButtonUp(button);

    /// <summary>Returns whether a mouse button transitioned down this tick.</summary>
    public bool IsButtonPressed(MouseButton button) => window.Mouse.IsButtonPressed(button);

    /// <summary>Returns whether a mouse button transitioned up this tick.</summary>
    public bool IsButtonReleased(MouseButton button) => window.Mouse.IsButtonReleased(button);

    /// <summary>Returns whether the main mouse button is currently down.</summary>
    public bool IsMainDown() => IsButtonDown(Main);

    /// <summary>Returns whether the main mouse button is currently up.</summary>
    public bool IsMainUp() => IsButtonUp(Main);

    /// <summary>Returns whether the main mouse button transitioned down this tick.</summary>
    public bool IsMainPressed() => IsButtonPressed(Main);

    /// <summary>Returns whether the main mouse button transitioned up this tick.</summary>
    public bool IsMainReleased() => IsButtonReleased(Main);

    /// <summary>Returns whether the secondary mouse button is currently down.</summary>
    public bool IsSecondaryDown() => IsButtonDown(Secondary);

    /// <summary>Returns whether the secondary mouse button is currently up.</summary>
    public bool IsSecondaryUp() => IsButtonUp(Secondary);

    /// <summary>Returns whether the secondary mouse button transitioned down this tick.</summary>
    public bool IsSecondaryPressed() => IsButtonPressed(Secondary);

    /// <summary>Returns whether the secondary mouse button transitioned up this tick.</summary>
    public bool IsSecondaryReleased() => IsButtonReleased(Secondary);
}
