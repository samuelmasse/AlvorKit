namespace AlvorKit;

/// <summary>Coordinates host window events into AlvorKit update, frame, and render callbacks.</summary>
public sealed class WindowLoop
{
    private readonly IWindowHost host;
    private readonly WindowMouse mouse;
    private readonly WindowMousePosition mousePosition;
    private readonly WindowKeyboard keyboard;
    private readonly WindowToggle toggle;
    private readonly WindowPhysical physical;
    private readonly WindowClose close;
    private readonly WindowDecoration decoration;
    private readonly WindowText text;
    private readonly WindowControls controls;
    private readonly WindowGamepads gamepads;
    private bool updating;
    private bool rendering;
    private bool dispatching;
    private bool unloaded;
    /// <summary>Allows a host game to own the fullscreen and vsync key bindings.</summary>
    private bool enableDefaultShortcuts = true;

    /// <summary>Gets or sets whether F11 and F12 apply the loop's fullscreen and vsync shortcuts.</summary>
    public bool EnableDefaultShortcuts { get => enableDefaultShortcuts; set => enableDefaultShortcuts = value; }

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

    /// <summary>Creates a loop around a host-specific window.</summary>
    public WindowLoop(IWindowHost host)
    {
        this.host = host;
        physical = new(host, DrawResizeFrame);
        mouse = new(host);
        mousePosition = new(host, physical);
        keyboard = new(host);
        toggle = new(host);
        decoration = new(host);
        text = new(host);
        controls = new(mouse, keyboard);
        gamepads = new(host);
        close = new(host, UnloadOnce);

        host.UpdateFrame += OnUpdateFrame;
        host.RenderFrame += OnRenderFrame;
    }

    /// <summary>Gets the underlying window host managed by this loop.</summary>
    internal IWindowHost Host => host;

    /// <summary>Gets mouse button and wheel state.</summary>
    internal WindowMouse Mouse => mouse;

    /// <summary>Gets cursor position and delta state.</summary>
    internal WindowMousePosition MousePosition => mousePosition;

    /// <summary>Gets keyboard key state.</summary>
    internal WindowKeyboard Keyboard => keyboard;

    /// <summary>Gets fullscreen and vsync toggle state.</summary>
    internal WindowToggle Toggle => toggle;

    /// <summary>Gets drawable size state.</summary>
    internal WindowPhysical Physical => physical;

    /// <summary>Gets close state.</summary>
    internal WindowClose Close => close;

    /// <summary>Gets decoration state.</summary>
    internal WindowDecoration Decoration => decoration;

    /// <summary>Gets text input state.</summary>
    internal WindowText Text => text;

    /// <summary>Gets control binding state.</summary>
    internal WindowControls Controls => controls;

    /// <summary>Gets polled gamepad state.</summary>
    internal WindowGamepads Gamepads => gamepads;

    /// <summary>Runs the host event loop until the host exits.</summary>
    public void Run()
    {
        host.Run();
        UnloadOnce();
    }

    private void UnloadOnce()
    {
        if (unloaded)
            return;

        unloaded = true;
        Unload?.Invoke();
    }

    private bool DrawResizeFrame()
    {
        if (host.IsExiting || updating || rendering)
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

        gamepads.Tick();
        mousePosition.Update();
        toggle.ApplyFocusVSync(host.IsFocused);

        if (!dispatching)
        {
            dispatching = true;
            try
            {
                Dispatch?.Invoke();
            }
            finally
            {
                dispatching = false;
            }
        }

        if (physical.Skips == 0)
        {
            updating = true;
            try
            {
                Update?.Invoke(e.Time);
            }
            finally
            {
                updating = false;
            }
        }

        if (physical.Skips > 0)
            physical.Skips--;

        if (enableDefaultShortcuts && keyboard.IsKeyPressed(Keys.F11))
            toggle.ToggleFullscreen();
        if (enableDefaultShortcuts && keyboard.IsKeyPressed(Keys.F12))
            toggle.CycleVSync();

        mouse.Tick();
        keyboard.Tick();
        text.Tick();
        controls.Tick();
    }

    private void OnRenderFrame(WindowFrameEvent e)
    {
        if (host.IsExiting)
            return;

        toggle.ApplyFocusVSync(host.IsFocused);
        rendering = true;
        Frame?.Invoke(e.Time);

        if (host.WindowState != WindowState.Minimized)
        {
            Render?.Invoke();
            FramebufferReady?.Invoke();
            SwapBuffers();
        }

        rendering = false;
    }

    private void SwapBuffers()
    {
        BeforeBufferSwap?.Invoke();
        host.SwapBuffers();
        AfterBufferSwap?.Invoke();
    }

    /// <summary>Clears held and transitional keyboard, mouse, text, and control state.</summary>
    internal void ResetInput()
    {
        keyboard.Reset();
        mouse.Reset();
        text.Tick();
        controls.Tick();
    }
}
