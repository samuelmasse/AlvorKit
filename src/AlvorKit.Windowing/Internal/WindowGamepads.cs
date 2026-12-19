namespace AlvorKit;

/// <summary>Tracks polled gamepad state, button/connection edges, and metadata for a window loop.</summary>
internal class WindowGamepads
{
    /// <summary>Maximum number of supported controller slots.</summary>
    internal const int MaxSlots = 16;

    private readonly IWindowHost window;
    private readonly SlotState[] slots = new SlotState[MaxSlots];
    private int tick = 1;

    /// <summary>Creates a per-loop gamepad tracker around the host window.</summary>
    internal WindowGamepads(IWindowHost window)
    {
        this.window = window;
        window.GamepadConnectionChanged += OnConnectionChanged;
    }

    /// <summary>Samples all controller slots for the current tick so edge detection sees every active device.</summary>
    internal void BeginTick()
    {
        for (var i = 0; i < MaxSlots; i++)
            Sample(i);
    }

    /// <summary>Commits current-tick snapshots into previous-tick state and advances the polling tick.</summary>
    internal void EndTick()
    {
        for (var i = 0; i < MaxSlots; i++)
        {
            ref var slot = ref Sample(i);
            slot.Previous = slot.Connected ? slot.Current : default;
            slot.WasConnected = slot.Connected;
            slot.JustConnected = false;
            slot.JustDisconnected = false;
        }

        tick++;

        if (tick == int.MaxValue)
        {
            for (var i = 0; i < MaxSlots; i++)
                slots[i].SampledTick = 0;

            tick = 1;
        }
    }

    /// <summary>Clears held button and axis state at a focus-loss or exclusive-input boundary.</summary>
    internal void Reset()
    {
        for (var i = 0; i < MaxSlots; i++)
        {
            slots[i].Current = default;
            slots[i].Previous = default;
            slots[i].JustConnected = false;
            slots[i].JustDisconnected = false;
            slots[i].SampledTick = 0;
        }
    }

    /// <summary>Releases held gamepad input on focus loss and invalidates cached tick samples across focus changes.</summary>
    internal void OnFocusChanged(bool focused)
    {
        for (var i = 0; i < MaxSlots; i++)
        {
            if (!focused)
                slots[i].Current = default;

            slots[i].SampledTick = 0;
        }
    }

    /// <summary>Returns whether a mapped gamepad is connected at the slot.</summary>
    internal bool IsConnected(int index) => (uint)index < MaxSlots && Sample(index).Connected;

    /// <summary>Returns whether the slot transitioned from disconnected to connected on this tick.</summary>
    internal bool WasConnected(int index) => (uint)index < MaxSlots && Sample(index).JustConnected;

    /// <summary>Returns whether the slot transitioned from connected to disconnected on this tick.</summary>
    internal bool WasDisconnected(int index) => (uint)index < MaxSlots && Sample(index).JustDisconnected;

    /// <summary>Returns the current polled state for the slot, or default when disconnected or unfocused.</summary>
    internal GamepadState State(int index) => (uint)index < MaxSlots && Sample(index).Connected ? slots[index].Current : default;

    /// <summary>Returns the previous tick's polled state for the slot, or default when disconnected.</summary>
    internal GamepadState PreviousState(int index) => (uint)index < MaxSlots && slots[index].WasConnected ? slots[index].Previous : default;

    /// <summary>Returns identity and glyph metadata for the controller slot.</summary>
    internal GamepadInfo Info(int index)
    {
        if ((uint)index >= MaxSlots)
            return new(index, false, false, string.Empty, string.Empty, GamepadGlyphStyle.Generic);

        ref var slot = ref Sample(index);

        if (!slot.InfoLoaded)
        {
            slot.Info = window.TryGetGamepadInfo(index, out var info)
                ? info
                : new(index, slot.Connected, slot.Connected, string.Empty, string.Empty, GamepadGlyphStyle.Generic);
            slot.InfoLoaded = true;
        }

        return slot.Info;
    }

    /// <summary>Returns whether any of the requested buttons are down on the gamepad slot.</summary>
    internal bool IsButtonDown(int index, GamepadButtons button) => State(index).IsButtonDown(button);

    /// <summary>Returns whether any requested button transitioned down on the current tick.</summary>
    internal bool IsButtonPressed(int index, GamepadButtons button)
    {
        if ((uint)index >= MaxSlots)
            return false;

        ref var slot = ref Sample(index);
        return slot.Connected && (slot.Current.Buttons & ~slot.Previous.Buttons & button) != 0;
    }

    /// <summary>Returns whether any requested button transitioned up on the current tick.</summary>
    internal bool IsButtonReleased(int index, GamepadButtons button)
    {
        if ((uint)index >= MaxSlots)
            return false;

        ref var slot = ref Sample(index);
        var currentButtons = slot.Connected ? slot.Current.Buttons : GamepadButtons.None;
        return (slot.Previous.Buttons & ~currentButtons & button) != 0;
    }

    /// <summary>Returns the axis value for the gamepad slot, or 0 when disconnected or unfocused.</summary>
    internal float Axis(int index, GamepadAxis axis) => State(index).Axis(axis);

    /// <summary>Returns the previous tick's axis value for the gamepad slot, or 0 when disconnected.</summary>
    internal float PreviousAxis(int index, GamepadAxis axis) => PreviousState(index).Axis(axis);

    /// <summary>Reads raw unmapped joystick state into caller-provided spans while the window is focused.</summary>
    internal bool TryGetRawJoystick(
        int index,
        Span<float> axes,
        out int axisCount,
        Span<byte> buttons,
        out int buttonCount,
        Span<byte> hats,
        out int hatCount)
    {
        if (!window.IsFocused)
        {
            axisCount = 0;
            buttonCount = 0;
            hatCount = 0;
            return false;
        }

        return window.TryGetRawJoystick(index, axes, out axisCount, buttons, out buttonCount, hats, out hatCount);
    }

    /// <summary>Applies SDL GameControllerDB-format mapping text to the host window.</summary>
    internal bool UpdateMappings(string mappings) => window.UpdateGamepadMappings(mappings);

    private ref SlotState Sample(int index)
    {
        ref var slot = ref slots[index];

        if (slot.SampledTick != tick)
        {
            var connected = window.TryGetGamepad(index, out var current);
            slot.Current = connected && window.IsFocused ? current : default;
            slot.Connected = connected;
            slot.SampledTick = tick;

            if (connected != slot.WasConnected)
            {
                slot.JustConnected = connected;
                slot.JustDisconnected = !connected;
                slot.InfoLoaded = false;
            }
        }

        return ref slot;
    }

    private void OnConnectionChanged(int index, bool connected)
    {
        if ((uint)index >= MaxSlots)
            return;

        slots[index].SampledTick = 0;
        slots[index].InfoLoaded = false;
    }

    private struct SlotState
    {
        public GamepadState Current;
        public GamepadState Previous;
        public GamepadInfo Info;
        public int SampledTick;
        public bool Connected;
        public bool WasConnected;
        public bool JustConnected;
        public bool JustDisconnected;
        public bool InfoLoaded;
    }
}
