namespace AlvorKit;

/// <summary>Tracks the most recently used input device family, active gamepad slot, and effective controller glyph style.</summary>
public class InputDeviceTracker(Keyboard keyboard, Mouse mouse, Gamepads gamepads)
{
    private const float PointerWakeDistanceSq = 16f;
    private const float StickActivityThreshold = 0.35f;
    private const float TriggerActivityThreshold = 0.25f;

    private InputDeviceKind activeDevice = InputDeviceKind.KeyboardMouse;
    private int activeGamepadSlot = -1;
    private Vec2 lastPointerPosition;
    private bool initializedPointer;

    /// <summary>Raised whenever <see cref="ActiveDevice"/> changes between keyboard/mouse and gamepad.</summary>
    public event Action<InputDeviceKind>? ActiveDeviceChanged;

    /// <summary>Gets the most recently active device category.</summary>
    public InputDeviceKind ActiveDevice => activeDevice;

    /// <summary>Gets the zero-based slot index of the most recently active connected gamepad, or -1 if none.</summary>
    public int ActiveGamepadSlot => activeGamepadSlot;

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
        if (activeGamepadSlot >= 0 && !gamepads.IsConnected(activeGamepadSlot))
            activeGamepadSlot = FindFirstConnectedSlot();

        if (!initializedPointer)
        {
            lastPointerPosition = mouse.Position;
            initializedPointer = true;
        }

        if (DetectGamepadActivity(out var padSlot))
        {
            activeGamepadSlot = padSlot;
            SetActiveDevice(InputDeviceKind.Gamepad);
            lastPointerPosition = mouse.Position;
            return;
        }

        if (DetectKeyboardMouseActivity())
        {
            SetActiveDevice(InputDeviceKind.KeyboardMouse);
            lastPointerPosition = mouse.Position;
        }
    }

    /// <summary>Explicitly sets the active device category (for example when keyboard-only navigation activates).</summary>
    public void SetActiveDevice(InputDeviceKind kind)
    {
        if (activeDevice == kind)
            return;

        activeDevice = kind;
        ActiveDeviceChanged?.Invoke(kind);
    }

    /// <summary>Returns the active connected gamepad slot, or the first connected slot, or -1 when none are connected.</summary>
    public int ResolveConnectedSlot()
    {
        if (activeGamepadSlot >= 0 && gamepads.IsConnected(activeGamepadSlot))
            return activeGamepadSlot;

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

    private bool DetectKeyboardMouseActivity()
    {
        if (!keyboard.PressedKeys.IsEmpty || !mouse.PressedButtons.IsEmpty || mouse.Wheel != Vec2.Zero)
            return true;

        if (mouse.Track && mouse.Delta.LengthSquared >= PointerWakeDistanceSq)
            return true;

        return (mouse.Position - lastPointerPosition).LengthSquared >= PointerWakeDistanceSq;
    }

    private bool DetectGamepadActivity(out int activeSlot)
    {
        for (var i = 0; i < Gamepads.MaxSlots; i++)
        {
            if (!gamepads.IsConnected(i))
                continue;

            var state = gamepads.State(i);

            if (state.Buttons != GamepadButtons.None
                || state.LeftStick.Length >= StickActivityThreshold
                || state.RightStick.Length >= StickActivityThreshold
                || state.LeftTrigger >= TriggerActivityThreshold
                || state.RightTrigger >= TriggerActivityThreshold)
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
}
