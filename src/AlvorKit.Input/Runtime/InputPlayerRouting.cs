namespace AlvorKit;

/// <summary>Defines which keyboard, mouse, and gamepad slot(s) feed one local player index.</summary>
/// <param name="AcceptKeyboardMouse">Whether this player accepts keyboard and mouse bindings.</param>
/// <param name="AcceptGamepad">Whether this player accepts gamepad and raw joystick bindings.</param>
/// <param name="GamepadSlot">Fixed gamepad slot (0..15), or -1 to automatically follow any connected gamepad.</param>
public readonly record struct InputPlayerRouting(bool AcceptKeyboardMouse, bool AcceptGamepad, int GamepadSlot)
{
    /// <summary>Single-player default: keyboard, mouse, and any connected gamepad slot.</summary>
    public static InputPlayerRouting AnyDevice => new(true, true, -1);

    /// <summary>Keyboard and mouse only (ignores gamepads).</summary>
    public static InputPlayerRouting KeyboardMouseOnly => new(true, false, -1);

    /// <summary>Keyboard, mouse, and one dedicated gamepad slot (for local multiplayer).</summary>
    public static InputPlayerRouting KeyboardAndGamepad(int slot) => new(true, true, ValidateSlot(slot));

    /// <summary>One dedicated gamepad slot only (ignores keyboard and mouse).</summary>
    public static InputPlayerRouting GamepadOnly(int slot) => new(false, true, ValidateSlot(slot));

    private static int ValidateSlot(int slot)
    {
        if ((uint)slot >= Gamepads.MaxSlots)
            throw new ArgumentOutOfRangeException(nameof(slot), "Gamepad slot must be between 0 and 15.");

        return slot;
    }
}
