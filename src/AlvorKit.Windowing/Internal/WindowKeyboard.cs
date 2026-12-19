namespace AlvorKit;

/// <summary>Tracks key down, press, release, repeat, modifier, hanging-chord, and layout-label state for a window loop.</summary>
internal class WindowKeyboard
{
    private const byte DownBit = 0b0000_0001;
    private const byte PressedBit = 0b0000_0010;
    private const byte ReleasedBit = 0b0000_0100;
    private const byte RepeatedBit = 0b0000_1000;
    private const byte HangingBit = 0b0001_0000;
    private const byte TransientMask = PressedBit | ReleasedBit | RepeatedBit;
    private const KeyModifiers LockModifierMask = KeyModifiers.CapsLock | KeyModifiers.NumLock;

    private readonly IWindowHost window;
    private readonly WindowCursorCapture cursorCapture;
    private readonly byte[] states;
    private readonly Keys[] pressedKeys;
    private readonly Keys[] releasedKeys;
    private int pressedCount;
    private int releasedCount;
    private KeyModifiers lockModifiers;

    /// <summary>Gets the keys that transitioned down during the current tick.</summary>
    internal ReadOnlySpan<Keys> PressedKeys => pressedKeys.AsSpan(0, pressedCount);

    /// <summary>Gets the keys that transitioned up during the current tick.</summary>
    internal ReadOnlySpan<Keys> ReleasedKeys => releasedKeys.AsSpan(0, releasedCount);

    /// <summary>Gets the currently active keyboard modifier bitmask.</summary>
    internal KeyModifiers Modifiers
    {
        get
        {
            var result = lockModifiers;

            if (IsKeyDown(Keys.LeftShift) || IsKeyDown(Keys.RightShift))
                result |= KeyModifiers.Shift;

            if (IsKeyDown(Keys.LeftControl) || IsKeyDown(Keys.RightControl))
                result |= KeyModifiers.Control;

            if (IsKeyDown(Keys.LeftAlt) || IsKeyDown(Keys.RightAlt))
                result |= KeyModifiers.Alt;

            if (IsKeyDown(Keys.LeftSuper) || IsKeyDown(Keys.RightSuper))
                result |= KeyModifiers.Super;

            return result;
        }
    }

    /// <summary>Creates a keyboard tracker from host key events.</summary>
    internal WindowKeyboard(IWindowHost window, WindowCursorCapture cursorCapture)
    {
        this.window = window;
        this.cursorCapture = cursorCapture;
        var count = (int)Keys.Last + 1;
        states = new byte[count];
        pressedKeys = new Keys[count];
        releasedKeys = new Keys[count];
        window.KeyDown += OnKeyDown;
        window.KeyUp += OnKeyUp;
    }

    /// <summary>Advances key transition state by one tick without allocating.</summary>
    internal void Tick()
    {
        var span = states.AsSpan();

        for (var i = 0; i < span.Length; i++)
            span[i] = (byte)(span[i] & ~TransientMask);

        pressedCount = 0;
        releasedCount = 0;
    }

    /// <summary>Clears all held, transition, hanging, and repeat state at a focus-loss or exclusive-input boundary.</summary>
    internal void Reset()
    {
        states.AsSpan().Clear();
        pressedCount = 0;
        releasedCount = 0;
    }

    /// <summary>Releases any currently held keys and hanging flags without discarding latched same-tick transitions.</summary>
    internal void ReleaseHeld()
    {
        var span = states.AsSpan();

        for (var i = 0; i < span.Length; i++)
            span[i] = (byte)(span[i] & ~(DownBit | HangingBit));
    }

    /// <summary>Returns whether the key is currently down.</summary>
    internal bool IsKeyDown(Keys key) => (State(key) & DownBit) != 0;

    /// <summary>Returns whether the key is currently up.</summary>
    internal bool IsKeyUp(Keys key) => (State(key) & DownBit) == 0;

    /// <summary>Returns whether the key transitioned down this tick, even if released before update.</summary>
    internal bool IsKeyPressed(Keys key) => (State(key) & PressedBit) != 0;

    /// <summary>Returns whether the key transitioned up this tick.</summary>
    internal bool IsKeyReleased(Keys key) => (State(key) & ReleasedBit) != 0;

    /// <summary>Returns whether the key pressed or repeated this tick.</summary>
    internal bool IsKeyPressedRepeated(Keys key) => (State(key) & (PressedBit | RepeatedBit)) != 0;

    /// <summary>Returns whether the key remained held after a modifier key was released.</summary>
    internal bool IsKeyHanging(Keys key) => (State(key) & HangingBit) != 0;

    /// <summary>Writes the localized OS keyboard-layout key label into <paramref name="destination"/>.</summary>
    internal bool TryGetKeyName(Keys key, Span<char> destination, out int written) =>
        window.TryGetKeyName(key, destination, out written);

    /// <summary>Finds the physical key that prints <paramref name="character"/> on the active OS keyboard layout.</summary>
    internal bool TryFindKeyByLayoutChar(char character, out Keys match)
    {
        Span<char> buffer = stackalloc char[16];
        var target = char.ToUpperInvariant(character);

        for (var i = (int)Keys.Apostrophe; i <= (int)Keys.GraveAccent; i++)
        {
            var candidate = (Keys)i;

            if (!window.TryGetKeyName(candidate, buffer, out var written) || written != 1)
                continue;

            if (char.ToUpperInvariant(buffer[0]) == target)
            {
                match = candidate;
                return true;
            }
        }

        match = Keys.Unknown;
        return false;
    }

    private void OnKeyDown(WindowKeyEvent e)
    {
        if (e.Key == Keys.Unknown)
            return;

        cursorCapture.OnKeyDown(e, Modifiers);
        lockModifiers = e.Modifiers & LockModifierMask;
        ref var state = ref State(e.Key);

        if ((state & DownBit) == 0 && !e.IsRepeat)
        {
            if ((state & PressedBit) == 0 && pressedCount < pressedKeys.Length)
                pressedKeys[pressedCount++] = e.Key;

            state |= PressedBit;
            state = (byte)(state & ~HangingBit);
        }

        state |= DownBit;

        if (e.IsRepeat)
            state |= RepeatedBit;
    }

    private void OnKeyUp(WindowKeyEvent e)
    {
        if (e.Key == Keys.Unknown)
            return;

        lockModifiers = e.Modifiers & LockModifierMask;
        ref var state = ref State(e.Key);

        if ((state & DownBit) != 0)
        {
            if ((state & ReleasedBit) == 0 && releasedCount < releasedKeys.Length)
                releasedKeys[releasedCount++] = e.Key;

            state |= ReleasedBit;
        }

        state = (byte)(state & ~(DownBit | HangingBit));

        if (IsModifierKey(e.Key))
            MarkHeldNonModifiersHanging();
    }

    private void MarkHeldNonModifiersHanging()
    {
        var span = states.AsSpan();

        for (var i = 0; i < span.Length; i++)
        {
            if ((span[i] & DownBit) != 0 && !IsModifierKey((Keys)i))
                span[i] |= HangingBit;
        }
    }

    private static bool IsModifierKey(Keys key) =>
        key is Keys.LeftShift or Keys.RightShift
            or Keys.LeftControl or Keys.RightControl
            or Keys.LeftAlt or Keys.RightAlt
            or Keys.LeftSuper or Keys.RightSuper;

    private ref byte State(Keys key)
    {
        var index = (int)key;

        if ((uint)index >= states.Length)
            throw new InvalidOperationException("Invalid window key.");

        return ref states[index];
    }
}
