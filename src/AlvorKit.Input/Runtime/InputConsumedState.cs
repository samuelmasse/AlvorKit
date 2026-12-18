namespace AlvorKit;

/// <summary>Tracks per-tick consumed hardware inputs across prioritized contexts without allocating.</summary>
internal class InputConsumedState
{
    private readonly bool[] keys = new bool[(int)Keys.Last + 1];
    private readonly bool[] mouseButtons = new bool[(int)MouseButton.Last + 1];
    private readonly GamepadButtons[] gamepadButtons = new GamepadButtons[Gamepads.MaxSlots];
    private readonly byte[] gamepadAxes = new byte[Gamepads.MaxSlots];
    private BlockFlags flags;

    /// <summary>Resets all consumed inputs and block flags at the start of a tick.</summary>
    internal void Clear()
    {
        keys.AsSpan().Clear();
        mouseButtons.AsSpan().Clear();
        gamepadButtons.AsSpan().Clear();
        gamepadAxes.AsSpan().Clear();
        flags = default;
    }

    /// <summary>Applies a context's blanket block policy for all lower-priority contexts.</summary>
    internal void ApplyBlockPolicy(InputBlockPolicy policy)
    {
        if ((policy & InputBlockPolicy.BlockKeyboard) != 0)
            flags.KeyboardBlocked = true;

        if ((policy & InputBlockPolicy.BlockMouse) != 0)
            flags.MouseBlocked = true;

        if ((policy & InputBlockPolicy.BlockGamepad) != 0)
            flags.GamepadBlocked = true;
    }

    internal bool IsKeyboardBlocked => flags.KeyboardBlocked;
    internal bool IsMouseBlocked => flags.MouseBlocked;
    internal bool IsGamepadBlocked => flags.GamepadBlocked;
    internal bool IsWheelConsumed => flags.WheelConsumed;
    internal bool IsMouseDeltaConsumed => flags.MouseDeltaConsumed;

    internal void SetGamepadBlocked(bool blocked) => flags.GamepadBlocked = blocked;

    internal bool IsKeyConsumed(Keys key) => flags.KeyboardBlocked || ((uint)key < keys.Length && keys[(int)key]);
    internal bool IsMouseButtonConsumed(MouseButton button) => flags.MouseBlocked || ((uint)button < mouseButtons.Length && mouseButtons[(int)button]);
    internal bool IsGamepadButtonConsumed(int slot, GamepadButtons button) =>
        flags.GamepadBlocked || ((uint)slot < gamepadButtons.Length && (gamepadButtons[slot] & button) != 0);
    internal bool IsGamepadAxisConsumed(int slot, GamepadAxis axis) =>
        flags.GamepadBlocked || ((uint)slot < gamepadAxes.Length && (gamepadAxes[slot] & (1 << (int)axis)) != 0);

    internal void ConsumeKey(Keys key)
    {
        if ((uint)key < keys.Length)
            keys[(int)key] = true;
    }

    internal void ConsumeMouseButton(MouseButton button)
    {
        if ((uint)button < mouseButtons.Length)
            mouseButtons[(int)button] = true;
    }

    internal void ConsumeWheel() => flags.WheelConsumed = true;
    internal void ConsumeMouseDelta() => flags.MouseDeltaConsumed = true;

    internal void ConsumeGamepadButton(int slot, GamepadButtons button)
    {
        if ((uint)slot < gamepadButtons.Length)
            gamepadButtons[slot] |= button;
    }

    internal void ConsumeGamepadAxis(int slot, GamepadAxis axis)
    {
        if ((uint)slot < gamepadAxes.Length)
            gamepadAxes[slot] |= (byte)(1 << (int)axis);
    }

    private struct BlockFlags
    {
        public bool KeyboardBlocked;
        public bool MouseBlocked;
        public bool GamepadBlocked;
        public bool WheelConsumed;
        public bool MouseDeltaConsumed;
    }
}
