namespace AlvorKit;

/// <summary>Tracks deterministic keyboard, mouse, text, and gamepad values injected through the agent event driver.</summary>
internal class AgentWindowInputState
{
    private readonly bool[] keys = new bool[(int)Keys.Last + 1];
    private readonly bool[] mouseButtons = new bool[(int)MouseButton.Last + 1];
    private readonly SyntheticGamepad[] gamepads = new SyntheticGamepad[Gamepads.MaxSlots];
    private readonly StringBuilder text = new();

    /// <summary>Gets held keyboard keys in enum order.</summary>
    internal IEnumerable<Keys> HeldKeys
    {
        get
        {
            for (var i = 0; i < keys.Length; i++)
            {
                if (keys[i])
                    yield return (Keys)i;
            }
        }
    }

    /// <summary>Gets held mouse buttons in enum order.</summary>
    internal IEnumerable<MouseButton> HeldMouseButtons
    {
        get
        {
            for (var i = 0; i < mouseButtons.Length; i++)
            {
                if (mouseButtons[i])
                    yield return (MouseButton)i;
            }
        }
    }

    /// <summary>Gets text queued since the last update frame.</summary>
    internal string PendingText => text.ToString();

    /// <summary>Gets whether any synthetic gamepad is currently connected.</summary>
    internal bool HasConnectedGamepads
    {
        get
        {
            for (var i = 0; i < gamepads.Length; i++)
            {
                if (gamepads[i].Connected)
                    return true;
            }

            return false;
        }
    }

    /// <summary>Records that a key is currently held.</summary>
    internal void PressKey(Keys key)
    {
        if (key == Keys.Unknown)
            return;

        keys[Index(key, keys.Length, nameof(key))] = true;
    }

    /// <summary>Records that a key is no longer held.</summary>
    internal void ReleaseKey(Keys key)
    {
        if (key == Keys.Unknown)
            return;

        keys[Index(key, keys.Length, nameof(key))] = false;
    }

    /// <summary>Records that a mouse button is currently held.</summary>
    internal void PressMouse(MouseButton button) => mouseButtons[Index(button, mouseButtons.Length, nameof(button))] = true;

    /// <summary>Records that a mouse button is no longer held.</summary>
    internal void ReleaseMouse(MouseButton button) => mouseButtons[Index(button, mouseButtons.Length, nameof(button))] = false;

    /// <summary>Connects a synthetic gamepad at <paramref name="slot"/>.</summary>
    internal void ConnectGamepad(int slot, string name, GamepadGlyphStyle style)
    {
        ValidateSlot(slot);
        var resolvedName = string.IsNullOrWhiteSpace(name) ? $"Agent Gamepad {slot}" : name;
        gamepads[slot] = new()
        {
            Connected = true,
            State = default,
            Info = new(slot, true, true, resolvedName, $"AGENT-{slot:D2}", style)
        };
    }

    /// <summary>Disconnects the synthetic gamepad at <paramref name="slot"/>.</summary>
    internal void DisconnectGamepad(int slot)
    {
        ValidateSlot(slot);
        gamepads[slot] = default;
    }

    /// <summary>Sets a synthetic gamepad button down or up, auto-connecting the slot if needed.</summary>
    internal void SetGamepadButton(int slot, GamepadButtons button, bool down)
    {
        ValidateSlot(slot);

        if (!gamepads[slot].Connected)
            ConnectGamepad(slot, string.Empty, GamepadGlyphStyle.Xbox);

        var current = gamepads[slot].State;
        var buttons = down ? current.Buttons | button : current.Buttons & ~button;
        gamepads[slot].State = current with { Buttons = buttons };
    }

    /// <summary>Sets a synthetic gamepad axis value, auto-connecting the slot if needed.</summary>
    internal void SetGamepadAxis(int slot, GamepadAxis axis, float value)
    {
        ValidateSlot(slot);

        if (!gamepads[slot].Connected)
            ConnectGamepad(slot, string.Empty, GamepadGlyphStyle.Xbox);

        var current = gamepads[slot].State;
        gamepads[slot].State = axis switch
        {
            GamepadAxis.LeftX => current with { LeftStick = (Math.Clamp(value, -1f, 1f), current.LeftStick.Y) },
            GamepadAxis.LeftY => current with { LeftStick = (current.LeftStick.X, Math.Clamp(value, -1f, 1f)) },
            GamepadAxis.RightX => current with { RightStick = (Math.Clamp(value, -1f, 1f), current.RightStick.Y) },
            GamepadAxis.RightY => current with { RightStick = (current.RightStick.X, Math.Clamp(value, -1f, 1f)) },
            GamepadAxis.LeftTrigger => current with { LeftTrigger = Math.Clamp(value, 0f, 1f) },
            GamepadAxis.RightTrigger => current with { RightTrigger = Math.Clamp(value, 0f, 1f) },
            _ => throw new ArgumentOutOfRangeException(nameof(axis))
        };
    }

    /// <summary>Reads synthetic gamepad state for <paramref name="slot"/>.</summary>
    internal bool TryGetGamepad(int slot, out GamepadState state)
    {
        if ((uint)slot >= gamepads.Length || !gamepads[slot].Connected)
        {
            state = default;
            return false;
        }

        state = gamepads[slot].State;
        return true;
    }

    /// <summary>Reads synthetic gamepad identity metadata for <paramref name="slot"/>.</summary>
    internal bool TryGetGamepadInfo(int slot, out GamepadInfo info)
    {
        if ((uint)slot >= gamepads.Length || !gamepads[slot].Connected)
        {
            info = new(slot, false, false, string.Empty, string.Empty, GamepadGlyphStyle.Generic);
            return false;
        }

        info = gamepads[slot].Info;
        return true;
    }

    /// <summary>Appends text that is pending for the next update frame.</summary>
    internal void AddText(Rune rune) => text.Append(rune);

    /// <summary>Clears text after it has had a frame to be observed by consumers.</summary>
    internal void ClearPendingText() => text.Clear();

    /// <summary>Clears every synthetic held input, gamepad state, and pending text value.</summary>
    internal void Reset()
    {
        keys.AsSpan().Clear();
        mouseButtons.AsSpan().Clear();
        gamepads.AsSpan().Clear();
        text.Clear();
    }

    private static void ValidateSlot(int slot)
    {
        if ((uint)slot >= Gamepads.MaxSlots)
            throw new ArgumentOutOfRangeException(nameof(slot), "Gamepad slot must be between 0 and 15.");
    }

    private static int Index<T>(T value, int length, string paramName) where T : struct, Enum
    {
        var index = Convert.ToInt32(value, CultureInfo.InvariantCulture);
        return index >= 0 && index < length
            ? index
            : throw new ArgumentOutOfRangeException(paramName, "Input enum value is outside the supported range.");
    }

    private struct SyntheticGamepad
    {
        public bool Connected;
        public GamepadState State;
        public GamepadInfo Info;
    }
}
