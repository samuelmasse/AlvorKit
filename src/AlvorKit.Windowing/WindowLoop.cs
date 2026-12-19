namespace AlvorKit;

/// <summary>Coordinates host window events into AlvorKit update, frame, and render callbacks.</summary>
public class WindowLoop
{
    private readonly IWindowHost host;
    private readonly WindowCursorCapture cursorCapture;
    private readonly WindowMouse mouse;
    private readonly WindowMousePosition mousePosition;
    private readonly WindowKeyboard keyboard;
    private readonly WindowToggle toggle;
    private readonly WindowPhysical physical;
    private readonly WindowText text;
    private LoopState state;

    /// <summary>Raised at a safe outer-frame boundary before game update work begins.</summary>
    internal event Action? Dispatch;

    /// <summary>Raised after the frame has been drawn and before the host swaps buffers.</summary>
    internal event Action? FramebufferReady;

    /// <summary>Raised when the loop performs logical work for the frame.</summary>
    public event Action<double>? Update;

    /// <summary>Raised immediately before render work.</summary>
    public event Action<double>? Frame;

    /// <summary>Raised when the loop should draw the current frame.</summary>
    public event Action? Render;

    /// <summary>Raised immediately before the host swaps the front and back buffers.</summary>
    public event Action? BeforeBufferSwap;

    /// <summary>Raised immediately after the host swaps the front and back buffers.</summary>
    public event Action? AfterBufferSwap;

    /// <summary>Raised once when the host requests close or the host loop ends.</summary>
    public event Action? Unload;

    /// <summary>Raised when one or more file or directory paths are dropped onto the window.</summary>
    public event Action<WindowFileDropEvent>? FilesDropped;

    /// <summary>Gets the underlying window host managed by this loop.</summary>
    internal IWindowHost Host => host;

    /// <summary>Gets mouse button and wheel state.</summary>
    internal WindowMouse Mouse => mouse;

    /// <summary>Gets focus-aware cursor capture coordination state.</summary>
    internal WindowCursorCapture CursorCapture => cursorCapture;

    /// <summary>Gets cursor position and delta state.</summary>
    internal WindowMousePosition MousePosition => mousePosition;

    /// <summary>Gets keyboard key state.</summary>
    internal WindowKeyboard Keyboard => keyboard;

    /// <summary>Gets fullscreen and vsync toggle state.</summary>
    internal WindowToggle Toggle => toggle;

    /// <summary>Gets drawable size state.</summary>
    internal WindowPhysical Physical => physical;

    /// <summary>Gets close state.</summary>
    internal WindowClose Close => state.Close;

    /// <summary>Gets decoration state.</summary>
    internal WindowDecoration Decoration => state.Decoration;

    /// <summary>Gets text input state.</summary>
    internal WindowText Text => text;

    /// <summary>Gets polled gamepad state.</summary>
    internal WindowGamepads Gamepads => state.Gamepads;

    /// <summary>Creates a loop around a host-specific window.</summary>
    public WindowLoop(IWindowHost host)
    {
        this.host = host;
        physical = new(host, DrawResizeFrame);
        cursorCapture = new(host, OnCaptureChanged);
        mouse = new(host, cursorCapture);
        mousePosition = new(host, physical, cursorCapture);
        keyboard = new(host, cursorCapture);
        toggle = new(host);
        text = new(host);
        state = new()
        {
            Decoration = new(host),
            Gamepads = new(host),
            Close = new(host, UnloadOnce)
        };

        host.UpdateFrame += OnUpdateFrame;
        host.RenderFrame += OnRenderFrame;
        host.FocusChanged += OnFocusChanged;
        host.FilesDropped += OnFilesDropped;
    }

    /// <summary>Runs the host event loop until the host exits.</summary>
    public void Run()
    {
        host.Run();
        UnloadOnce();
    }

    /// <summary>Clears held and transitional keyboard, mouse, text, and gamepad state.</summary>
    internal void ResetInput()
    {
        cursorCapture.ResetTransient();
        keyboard.Reset();
        mouse.Reset();
        text.Tick();
        state.Gamepads.Reset();
    }

    private void OnCaptureChanged() => mousePosition?.OnCaptureChanged();

    private void OnFocusChanged(bool focused)
    {
        cursorCapture.OnFocusChanged(focused);
        state.Gamepads.OnFocusChanged(focused);

        if (!focused)
        {
            keyboard.ReleaseHeld();
            mouse.ReleaseHeld();
        }
    }

    private void OnFilesDropped(WindowFileDropEvent e) => FilesDropped?.Invoke(e);

    private void UnloadOnce()
    {
        if (state.Unloaded)
            return;

        state.Unloaded = true;
        Unload?.Invoke();
    }

    private bool DrawResizeFrame()
    {
        if (host.IsExiting || state.Updating || state.Rendering)
            return false;

        Update?.Invoke(0);
        Render?.Invoke();
        FramebufferReady?.Invoke();
        SwapBuffers();
        return true;
    }

    private void OnUpdateFrame(WindowFrameEvent e)
    {
        if (host.IsExiting)
            return;

        state.Gamepads.BeginTick();
        mousePosition.Update();
        toggle.ApplyFocusVSync(host.IsFocused);

        if (!state.Dispatching)
        {
            state.Dispatching = true;

            try
            {
                Dispatch?.Invoke();
            }
            finally
            {
                state.Dispatching = false;
            }
        }

        if (physical.Skips == 0)
        {
            state.Updating = true;

            try
            {
                Update?.Invoke(e.Time);
            }
            finally
            {
                state.Updating = false;
            }
        }

        if (physical.Skips > 0)
            physical.Skips--;

        mouse.Tick();
        keyboard.Tick();
        text.Tick();
        state.Gamepads.EndTick();
    }

    private void OnRenderFrame(WindowFrameEvent e)
    {
        if (host.IsExiting)
            return;

        toggle.ApplyFocusVSync(host.IsFocused);
        state.Rendering = true;
        Frame?.Invoke(e.Time);

        if (host.WindowState != WindowState.Minimized)
        {
            Render?.Invoke();
            FramebufferReady?.Invoke();
            SwapBuffers();
        }

        state.Rendering = false;
    }

    private void SwapBuffers()
    {
        BeforeBufferSwap?.Invoke();
        host.SwapBuffers();
        AfterBufferSwap?.Invoke();
    }

    private struct LoopState
    {
        public WindowClose Close;
        public WindowDecoration Decoration;
        public WindowGamepads Gamepads;
        public bool Updating;
        public bool Rendering;
        public bool Dispatching;
        public bool Unloaded;
    }
}
