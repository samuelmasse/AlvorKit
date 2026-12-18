namespace AlvorKit;

/// <summary>Reads polled gamepad state, button/connection edges, identity metadata, and raw joystick state from a window loop.</summary>
public class Gamepads(WindowLoop window)
{
    /// <summary>Maximum number of supported controller slots.</summary>
    public const int MaxSlots = WindowGamepads.MaxSlots;

    /// <summary>Returns whether a mapped gamepad is connected at the slot.</summary>
    public bool IsConnected(int index) => window.Gamepads.IsConnected(index);

    /// <summary>Returns whether the slot transitioned from disconnected to connected on this tick.</summary>
    public bool WasConnected(int index) => window.Gamepads.WasConnected(index);

    /// <summary>Returns whether the slot transitioned from connected to disconnected on this tick.</summary>
    public bool WasDisconnected(int index) => window.Gamepads.WasDisconnected(index);

    /// <summary>Returns the current polled state for the gamepad slot, or default when disconnected.</summary>
    public GamepadState State(int index) => window.Gamepads.State(index);

    /// <summary>Returns the previous tick's polled state for the gamepad slot, or default when disconnected.</summary>
    public GamepadState PreviousState(int index) => window.Gamepads.PreviousState(index);

    /// <summary>Returns identity and glyph metadata for the controller slot.</summary>
    public GamepadInfo Info(int index) => window.Gamepads.Info(index);

    /// <summary>Returns whether any of the requested buttons are down on the gamepad slot.</summary>
    public bool IsButtonDown(int index, GamepadButtons button) => window.Gamepads.IsButtonDown(index, button);

    /// <summary>Returns whether any of the requested buttons transitioned down on the current tick.</summary>
    public bool IsButtonPressed(int index, GamepadButtons button) => window.Gamepads.IsButtonPressed(index, button);

    /// <summary>Returns whether any of the requested buttons transitioned up on the current tick.</summary>
    public bool IsButtonReleased(int index, GamepadButtons button) => window.Gamepads.IsButtonReleased(index, button);

    /// <summary>Returns the axis value for the gamepad slot, or 0 when disconnected.</summary>
    public float Axis(int index, GamepadAxis axis) => window.Gamepads.Axis(index, axis);

    /// <summary>Returns the previous tick's axis value for the gamepad slot, or 0 when disconnected.</summary>
    public float PreviousAxis(int index, GamepadAxis axis) => window.Gamepads.PreviousAxis(index, axis);

    /// <summary>Reads raw unmapped joystick axes, buttons, and hats into caller-provided buffers.</summary>
    public bool TryGetRawJoystick(
        int index,
        Span<float> axes,
        out int axisCount,
        Span<byte> buttons,
        out int buttonCount,
        Span<byte> hats,
        out int hatCount) =>
        window.Gamepads.TryGetRawJoystick(index, axes, out axisCount, buttons, out buttonCount, hats, out hatCount);

    /// <summary>Applies SDL GameControllerDB-format mapping text to the host window.</summary>
    public bool UpdateMappings(string mappings) => window.Gamepads.UpdateMappings(mappings);
}
