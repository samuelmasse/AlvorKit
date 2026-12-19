namespace AlvorKit;

/// <summary>Tracks mouse button down, latched press/release edges, and wheel state for a window loop.</summary>
internal class WindowMouse
{
    private const byte DownBit = 0b0000_0001;
    private const byte PressedBit = 0b0000_0010;
    private const byte ReleasedBit = 0b0000_0100;
    private const byte TransientMask = PressedBit | ReleasedBit;

    private readonly IWindowHost window;
    private readonly WindowCursorCapture cursorCapture;
    private readonly byte[] states;
    private readonly MouseButton[] pressedButtons;
    private readonly MouseButton[] releasedButtons;
    private Vec2 wheel;
    private int pressedCount;
    private int releasedCount;

    /// <summary>Gets the sum of wheel offsets received since the previous tick.</summary>
    internal Vec2 Wheel => wheel;

    /// <summary>Gets the buttons that transitioned down during the current tick.</summary>
    internal ReadOnlySpan<MouseButton> PressedButtons => pressedButtons.AsSpan(0, pressedCount);

    /// <summary>Gets the buttons that transitioned up during the current tick.</summary>
    internal ReadOnlySpan<MouseButton> ReleasedButtons => releasedButtons.AsSpan(0, releasedCount);

    /// <summary>Gets or sets the cursor capture and visibility mode.</summary>
    internal CursorMode CursorMode
    {
        get => cursorCapture.Mode;
        set => cursorCapture.Mode = value;
    }

    /// <summary>Gets whether pointer capture is actively engaged on the host window.</summary>
    internal bool IsCursorCaptured => cursorCapture.IsCursorCaptured;

    /// <summary>Gets or sets the requested visual cursor shape.</summary>
    internal CursorShape CursorShape
    {
        get => window.CursorShape;
        set => window.CursorShape = value;
    }

    /// <summary>Creates a mouse tracker from host mouse events.</summary>
    internal WindowMouse(IWindowHost window, WindowCursorCapture cursorCapture)
    {
        this.window = window;
        this.cursorCapture = cursorCapture;
        var count = (int)MouseButton.Last + 1;
        states = new byte[count];
        pressedButtons = new MouseButton[count];
        releasedButtons = new MouseButton[count];
        window.MouseDown += OnMouseDown;
        window.MouseUp += OnMouseUp;
        window.MouseWheel += OnMouseWheel;
    }

    /// <summary>Advances button transition and wheel state by one tick without allocating.</summary>
    internal void Tick()
    {
        var span = states.AsSpan();

        for (var i = 0; i < span.Length; i++)
            span[i] = (byte)(span[i] & ~TransientMask);

        pressedCount = 0;
        releasedCount = 0;
        wheel = default;
    }

    /// <summary>Clears all held, transition, and wheel state at a focus-loss or exclusive-input boundary.</summary>
    internal void Reset()
    {
        states.AsSpan().Clear();
        pressedCount = 0;
        releasedCount = 0;
        wheel = default;
    }

    /// <summary>Releases any currently held buttons without discarding latched same-tick transitions or wheel deltas.</summary>
    internal void ReleaseHeld()
    {
        var span = states.AsSpan();

        for (var i = 0; i < span.Length; i++)
            span[i] = (byte)(span[i] & ~DownBit);
    }

    /// <summary>Returns whether a button is currently down.</summary>
    internal bool IsButtonDown(MouseButton button) => (State(button) & DownBit) != 0;

    /// <summary>Returns whether a button is currently up.</summary>
    internal bool IsButtonUp(MouseButton button) => (State(button) & DownBit) == 0;

    /// <summary>Returns whether a button transitioned down this tick, even if released before update.</summary>
    internal bool IsButtonPressed(MouseButton button) => (State(button) & PressedBit) != 0;

    /// <summary>Returns whether a button transitioned up this tick.</summary>
    internal bool IsButtonReleased(MouseButton button) => (State(button) & ReleasedBit) != 0;

    private void OnMouseDown(WindowMouseButtonEvent e)
    {
        if (cursorCapture.TryConsumeMouseDown(e.Button))
            return;

        ref var state = ref State(e.Button);

        if ((state & DownBit) == 0)
        {
            if ((state & PressedBit) == 0 && pressedCount < pressedButtons.Length)
                pressedButtons[pressedCount++] = e.Button;

            state |= PressedBit;
        }

        state |= DownBit;
    }

    private void OnMouseUp(WindowMouseButtonEvent e)
    {
        if (cursorCapture.TryConsumeMouseUp(e.Button))
            return;

        ref var state = ref State(e.Button);

        if ((state & DownBit) != 0)
        {
            if ((state & ReleasedBit) == 0 && releasedCount < releasedButtons.Length)
                releasedButtons[releasedCount++] = e.Button;

            state |= ReleasedBit;
        }

        state = (byte)(state & ~DownBit);
    }

    /// <summary>Preserves every wheel delta until the update consumes the current tick.</summary>
    private void OnMouseWheel(WindowMouseWheelEvent e)
    {
        if (cursorCapture.IsCaptureSuspended)
            return;

        wheel += e.Offset;
    }

    private ref byte State(MouseButton button)
    {
        var index = (int)button;

        if ((uint)index >= states.Length)
            throw new InvalidOperationException("Invalid mouse button.");

        return ref states[index];
    }
}
