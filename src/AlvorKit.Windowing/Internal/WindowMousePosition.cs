namespace AlvorKit;

/// <summary>Tracks cursor position and frame-to-frame delta for a window loop.</summary>
internal sealed class WindowMousePosition
{
    private readonly IWindowHost window;
    private readonly WindowPhysical physical;
    private readonly WindowCursorCapture cursorCapture;
    private Vec2 position;
    private Vec2 delta;
    private Vec2u lastWindowSize;
    private Vec2 lastPosition;
    private int skips;
    private bool track;

    /// <summary>Creates a cursor tracker from host mouse movement.</summary>
    internal WindowMousePosition(IWindowHost window, WindowPhysical physical, WindowCursorCapture cursorCapture)
    {
        this.window = window;
        this.physical = physical;
        this.cursorCapture = cursorCapture;
        position = window.MousePosition;
        window.MouseMove += OnMouseMove;
    }

    /// <summary>Gets or sets the cursor position in drawable client coordinates.</summary>
    internal Vec2 Position
    {
        get => position;
        set
        {
            if (cursorCapture.IsCaptureSuspended)
                return;

            position = value;
            lastPosition = value;
            window.MousePosition = value;
        }
    }

    /// <summary>Gets the tracked cursor delta.</summary>
    internal Vec2 Delta => delta;

    /// <summary>Gets or sets whether delta tracking is active.</summary>
    internal bool Track
    {
        get => track;
        set
        {
            if (track == value)
                return;

            track = value;

            if (!value)
                OnCaptureChanged();
        }
    }

    /// <summary>Clears pending delta and arms skip frames across a cursor-capture transition.</summary>
    internal void OnCaptureChanged()
    {
        delta = default;
        skips = 2;
    }

    /// <summary>Advances cursor delta state by one update.</summary>
    internal void Update()
    {
        var dp = position - lastPosition;

        if (physical.Size != lastWindowSize || !window.IsFocused)
        {
            lastWindowSize = physical.Size;
            delta = default;
            skips = 1;
        }
        else if (cursorCapture.IsCaptureSuspended || !track)
        {
            delta = default;
            skips = 2;
        }
        else
        {
            delta = skips == 0 ? dp : default;

            if (skips > 0 && dp != Vec2.Zero)
                skips--;
        }

        lastPosition = position;
    }

    private void OnMouseMove(WindowMouseMoveEvent e) => position = e.Position;
}
