namespace AlvorKit;

/// <summary>Tracks the most recently used input device family, active gamepad slot, and effective controller glyph style.</summary>
public class InputDeviceTracker(Keyboard keyboard, Mouse mouse, Gamepads gamepads)
{
    private const float PointerWakeDistanceSq = 16f;
    private const float StickActivityThreshold = 0.35f;
    private const float TriggerActivityThreshold = 0.25f;

    private TrackerState state = new() { ActiveGamepadSlot = -1 };

    /// <summary>Raised whenever <see cref="ActiveDevice"/> changes between keyboard/mouse and gamepad.</summary>
    public event Action<InputDeviceKind>? ActiveDeviceChanged;

    /// <summary>Gets the most recently active device category.</summary>
    public InputDeviceKind ActiveDevice => state.ActiveDevice;

    /// <summary>Gets the zero-based slot index of the most recently active connected gamepad, or -1 if none.</summary>
    public int ActiveGamepadSlot => state.ActiveGamepadSlot;

    /// <summary>Gets whether any connected gamepad produced button, stick, or trigger activity on the current tick.</summary>
    public bool HasGamepadActivity => state.HasGamepadActivity;

    /// <summary>Gets whether pointer movement, mouse button press, or wheel activity occurred on the current tick.</summary>
    public bool HasPointerActivity => state.HasPointerActivity;

    /// <summary>Gets whether any keyboard key transitioned down on the current tick.</summary>
    public bool HasKeyboardActivity => state.HasKeyboardActivity;

    /// <summary>Returns the effective controller glyph family honoring <paramref name="preference"/>.</summary>
    public GamepadGlyphStyle ResolveGlyphStyle(InputGlyphPreference preference)
    {
        if (preference != InputGlyphPreference.Auto)
            return preference switch
            {
                InputGlyphPreference.Xbox => GamepadGlyphStyle.Xbox,
                InputGlyphPreference.PlayStation => GamepadGlyphStyle.PlayStation,
                InputGlyphPreference.Nintendo => GamepadGlyphStyle.Nintendo,
                _ => GamepadGlyphStyle.Generic
            };

        var slot = ResolveConnectedSlot();
        return slot >= 0 ? gamepads.Info(slot).GlyphStyle : GamepadGlyphStyle.Xbox;
    }

    /// <summary>Samples current-tick keyboard, mouse, and gamepad activity without allocating.</summary>
    public void Update()
    {
        state.HasGamepadActivity = false;
        state.HasPointerActivity = false;
        state.HasKeyboardActivity = false;

        if (state.ActiveGamepadSlot >= 0 && !gamepads.IsConnected(state.ActiveGamepadSlot))
            state.ActiveGamepadSlot = FindFirstConnectedSlot();

        if (!state.InitializedPointer)
        {
            state.LastPointerPosition = mouse.Position;
            state.InitializedPointer = true;
        }

        if (DetectGamepadActivity(out var padSlot))
        {
            state.HasGamepadActivity = true;
            state.ActiveGamepadSlot = padSlot;
            SetActiveDevice(InputDeviceKind.Gamepad);
            state.LastPointerPosition = mouse.Position;
            return;
        }

        var pointer = DetectPointerActivity();
        var keys = !keyboard.PressedKeys.IsEmpty;
        state.HasPointerActivity = pointer;
        state.HasKeyboardActivity = keys;

        if (pointer || keys)
        {
            SetActiveDevice(InputDeviceKind.KeyboardMouse);

            if (pointer)
                state.LastPointerPosition = mouse.Position;
        }
    }

    /// <summary>Explicitly sets the active device category (for example when keyboard-only navigation activates).</summary>
    public void SetActiveDevice(InputDeviceKind kind)
    {
        if (state.ActiveDevice == kind)
            return;

        state.ActiveDevice = kind;
        ActiveDeviceChanged?.Invoke(kind);
    }

    /// <summary>Returns the active connected gamepad slot, or the first connected slot, or -1 when none are connected.</summary>
    public int ResolveConnectedSlot()
    {
        if (state.ActiveGamepadSlot >= 0 && gamepads.IsConnected(state.ActiveGamepadSlot))
            return state.ActiveGamepadSlot;

        return FindFirstConnectedSlot();
    }

    /// <summary>Resolves a zero-based connected-gamepad ordinal (0 = 1st connected controller), or active slot when negative.</summary>
    public int ResolveConnectedSlotByOrdinal(int ordinal)
    {
        if (ordinal < 0)
            return ResolveConnectedSlot();

        var found = 0;

        for (var i = 0; i < Gamepads.MaxSlots; i++)
        {
            if (!gamepads.IsConnected(i))
                continue;

            if (found == ordinal)
                return i;

            found++;
        }

        return -1;
    }

    private bool DetectPointerActivity()
    {
        if (!mouse.PressedButtons.IsEmpty || mouse.Wheel != Vec2.Zero)
            return true;

        if (mouse.Track && mouse.Delta.LengthSquared >= PointerWakeDistanceSq)
            return true;

        return (mouse.Position - state.LastPointerPosition).LengthSquared >= PointerWakeDistanceSq;
    }

    private bool DetectGamepadActivity(out int activeSlot)
    {
        for (var i = 0; i < Gamepads.MaxSlots; i++)
        {
            if (!gamepads.IsConnected(i))
                continue;

            var pad = gamepads.State(i);
            var sticks = pad.LeftStick.Length >= StickActivityThreshold || pad.RightStick.Length >= StickActivityThreshold;
            var triggers = pad.LeftTrigger >= TriggerActivityThreshold || pad.RightTrigger >= TriggerActivityThreshold;

            if (pad.Buttons != GamepadButtons.None || sticks || triggers)
            {
                activeSlot = i;
                return true;
            }
        }

        activeSlot = -1;
        return false;
    }

    private int FindFirstConnectedSlot()
    {
        for (var i = 0; i < Gamepads.MaxSlots; i++)
        {
            if (gamepads.IsConnected(i))
                return i;
        }

        return -1;
    }

    private struct TrackerState
    {
        public InputDeviceKind ActiveDevice;
        public int ActiveGamepadSlot;
        public Vec2 LastPointerPosition;
        public bool InitializedPointer;
        public bool HasGamepadActivity;
        public bool HasPointerActivity;
        public bool HasKeyboardActivity;
    }
}
