namespace AlvorKit;

/// <summary>GLFW-backed implementation of the AlvorKit window host contract.</summary>
[ExcludeFromCodeCoverage]
public class GlfwWindowHost : IWindowHost, IDisposable
{
    private readonly GlfwWindowRuntime runtime;
    private readonly GlfwWindowCallbacks? callbacks;

    /// <summary>Gets the GLFW API supplied to this host.</summary>
    protected Glfw Glfw => runtime.Glfw;
    /// <summary>Gets the GLFW window supplied to this host.</summary>
    protected GlfwWindow Window => runtime.Window;
    /// <summary>Gets whether the current native poll should be allowed to publish user-controlled callbacks.</summary>
    protected virtual bool AcceptsNativeEvents => true;
    /// <inheritdoc />
    public virtual bool IsExiting => runtime.IsExiting;
    /// <inheritdoc />
    public virtual bool IsFocused => runtime.IsFocused;
    /// <inheritdoc />
    public virtual bool IsFullscreen => runtime.IsFullscreen;
    /// <inheritdoc />
    public virtual Vec2u MonitorSize => runtime.MonitorSize;
    /// <inheritdoc />
    public virtual float MonitorScale => runtime.MonitorScale;
    /// <inheritdoc />
    public virtual int MonitorIndex { get => runtime.MonitorIndex; set => runtime.MonitorIndex = value; }
    /// <inheritdoc />
    public virtual bool IsVisible { get => runtime.IsVisible; set => runtime.IsVisible = value; }
    /// <inheritdoc />
    public virtual Vec2u ClientSize { get => runtime.ClientSize; set => runtime.ClientSize = value; }
    /// <inheritdoc />
    public virtual Vec2 MousePosition { get => runtime.MousePosition; set => runtime.MousePosition = value; }
    /// <inheritdoc />
    public virtual WindowState WindowState { get => runtime.WindowState; set => runtime.WindowState = value; }
    /// <inheritdoc />
    public virtual CursorMode CursorMode { get => runtime.CursorMode; set => runtime.CursorMode = value; }
    /// <inheritdoc />
    public virtual CursorShape CursorShape { get => runtime.CursorShape; set => runtime.CursorShape = value; }
    /// <inheritdoc />
    public virtual VSyncMode VSyncMode { get => runtime.VSyncMode; set => runtime.VSyncMode = value; }
    /// <inheritdoc />
    public virtual int MaxFps { get => runtime.MaxFps; set => runtime.MaxFps = value; }
    /// <inheritdoc />
    public virtual int BackgroundMaxFps { get => runtime.BackgroundMaxFps; set => runtime.BackgroundMaxFps = value; }
    /// <inheritdoc />
    public virtual string Title { get => runtime.Title; set => runtime.Title = value; }
    /// <inheritdoc />
    public virtual string Clipboard { get => runtime.Clipboard; set => runtime.Clipboard = value; }

    /// <summary>Wraps an existing OpenGL GLFW window and registers AlvorKit window callbacks.</summary>
    public GlfwWindowHost(Glfw glfw, GlfwWindow window)
        : this(glfw, window, new GlfwOpenGLPresenter(glfw, window), true) { }

    /// <summary>Wraps an existing GLFW window with a graphics-API presenter and registers AlvorKit window callbacks.</summary>
    public GlfwWindowHost(Glfw glfw, GlfwWindow window, IGraphicsPresenter presenter)
        : this(glfw, window, presenter, true) { }

    /// <summary>Wraps an existing GLFW window with a graphics-API presenter and optional native callback attachment.</summary>
    protected GlfwWindowHost(Glfw glfw, GlfwWindow window, IGraphicsPresenter presenter, bool attachNative)
    {
        runtime = new(glfw, window, presenter);

        if (!attachNative)
            return;

        GlfwWindowsDarkMode.TryEnable(glfw, window);
        GlfwGamepadMappings.ApplyEmbedded(glfw);
        callbacks = new(
            runtime.Glfw,
            runtime.Window,
            AcceptClosing,
            AcceptMove,
            AcceptResize,
            AcceptMouseMove,
            AcceptMouseWheel,
            AcceptMouseDown,
            AcceptMouseUp,
            AcceptKeyDown,
            AcceptKeyUp,
            AcceptFocus,
            runtime.AcceptIconify,
            runtime.AcceptMaximize,
            AcceptTextInput,
            AcceptGamepadConnection,
            AcceptFilesDropped);
        callbacks.Register();
    }

    /// <inheritdoc />
    public event Action? Closing;
    /// <inheritdoc />
    public event Action<WindowFrameEvent>? UpdateFrame;
    /// <inheritdoc />
    public event Action<WindowFrameEvent>? RenderFrame;
    /// <inheritdoc />
    public event Action<WindowMouseButtonEvent>? MouseDown;
    /// <inheritdoc />
    public event Action<WindowMouseButtonEvent>? MouseUp;
    /// <inheritdoc />
    public event Action<WindowMouseWheelEvent>? MouseWheel;
    /// <inheritdoc />
    public event Action<WindowMouseMoveEvent>? MouseMove;
    /// <inheritdoc />
    public event Action<WindowKeyEvent>? KeyDown;
    /// <inheritdoc />
    public event Action<WindowKeyEvent>? KeyUp;
    /// <inheritdoc />
    public event Action<WindowPositionEvent>? Move;
    /// <inheritdoc />
    public event Action<WindowResizeEvent>? Resize;
    /// <inheritdoc />
    public event Action<WindowTextInputEvent>? TextInput;
    /// <inheritdoc />
    public event Action<bool>? FocusChanged;
    /// <inheritdoc />
    public event Action<int, bool>? GamepadConnectionChanged;
    /// <inheritdoc />
    public event Action<WindowFileDropEvent>? FilesDropped;

    /// <inheritdoc />
    public virtual void GetMonitors(List<MonitorInfo> destination) => runtime.GetMonitors(destination);
    /// <inheritdoc />
    public virtual void Close() => runtime.Close();
    /// <inheritdoc />
    public virtual void CancelClose() => runtime.CancelClose();
    /// <inheritdoc />
    public virtual void SwapBuffers() => runtime.SwapBuffers();
    /// <inheritdoc />
    public virtual bool TryGetGamepad(int index, out GamepadState state) => runtime.TryGetGamepad(index, out state);
    /// <inheritdoc />
    public virtual bool TryGetGamepadInfo(int index, out GamepadInfo info) => runtime.TryGetGamepadInfo(index, out info);
    /// <inheritdoc />
    public virtual bool TryGetRawJoystick(
        int index, Span<float> axes, out int axisCount, Span<byte> buttons, out int buttonCount, Span<byte> hats, out int hatCount) =>
        runtime.TryGetRawJoystick(index, axes, out axisCount, buttons, out buttonCount, hats, out hatCount);
    /// <inheritdoc />
    public virtual bool UpdateGamepadMappings(string mappings) => runtime.UpdateGamepadMappings(mappings);
    /// <inheritdoc />
    public virtual bool TryGetKeyName(Keys key, Span<char> destination, out int written) =>
        runtime.TryGetKeyName(key, destination, out written);
    /// <inheritdoc />
    public virtual void SetIcon(Vec2u size, ReadOnlySpan<Vec4u8> pixels) => runtime.SetIcon(size, pixels);
    /// <inheritdoc />
    public virtual void SetIcons(ReadOnlySpan<WindowIconImage> images) => runtime.SetIcons(images);
    /// <inheritdoc />
    public virtual void Run() => runtime.Run(BeforePollEvents, AfterPollEvents, OnUpdateFrame, OnRenderFrame);
    /// <summary>Releases GLFW cursor resources owned by this host.</summary>
    public virtual void Dispose() => runtime.Dispose();

    /// <summary>Raises the close-request event.</summary>
    protected void OnClosing() => Closing?.Invoke();
    /// <summary>Raises an update-frame event.</summary>
    protected void OnUpdateFrame(WindowFrameEvent e) => UpdateFrame?.Invoke(e);
    /// <summary>Raises a render-frame event.</summary>
    protected void OnRenderFrame(WindowFrameEvent e) => RenderFrame?.Invoke(e);
    /// <summary>Raises a mouse-down event.</summary>
    protected void OnMouseDown(WindowMouseButtonEvent e) => MouseDown?.Invoke(e);
    /// <summary>Raises a mouse-up event.</summary>
    protected void OnMouseUp(WindowMouseButtonEvent e) => MouseUp?.Invoke(e);
    /// <summary>Raises a mouse-wheel event.</summary>
    protected void OnMouseWheel(WindowMouseWheelEvent e) => MouseWheel?.Invoke(e);
    /// <summary>Raises a mouse-move event.</summary>
    protected void OnMouseMove(WindowMouseMoveEvent e) => MouseMove?.Invoke(e);
    /// <summary>Raises a key-down event.</summary>
    protected void OnKeyDown(WindowKeyEvent e) => KeyDown?.Invoke(e);
    /// <summary>Raises a key-up event.</summary>
    protected void OnKeyUp(WindowKeyEvent e) => KeyUp?.Invoke(e);
    /// <summary>Raises a window-move event.</summary>
    protected void OnMove(WindowPositionEvent e) => Move?.Invoke(e);
    /// <summary>Raises a window-resize event.</summary>
    protected void OnResize(WindowResizeEvent e) => Resize?.Invoke(e);
    /// <summary>Raises a text-input event.</summary>
    protected void OnTextInput(WindowTextInputEvent e) => TextInput?.Invoke(e);
    /// <summary>Raises a window-focus transition event.</summary>
    protected void OnFocusChanged(bool focused) => FocusChanged?.Invoke(focused);
    /// <summary>Raises a controller hot-plug connection event.</summary>
    protected void OnGamepadConnectionChanged(int index, bool connected) => GamepadConnectionChanged?.Invoke(index, connected);
    /// <summary>Raises a file-drop event.</summary>
    protected void OnFilesDropped(WindowFileDropEvent e) => FilesDropped?.Invoke(e);

    /// <summary>Runs immediately before GLFW polls native events.</summary>
    protected virtual void BeforePollEvents() { }
    /// <summary>Runs immediately after GLFW finishes polling native events.</summary>
    protected virtual void AfterPollEvents() { }

    private void AcceptClosing() { if (AcceptsNativeEvents) OnClosing(); else runtime.CancelClose(); }
    private void AcceptMove(WindowPositionEvent e) { runtime.InvalidateMonitorCache(); OnMove(e); }
    private void AcceptResize(WindowResizeEvent e) { runtime.InvalidateMonitorCache(); OnResize(e); }
    private void AcceptMouseMove(WindowMouseMoveEvent e) { if (AcceptsNativeEvents) OnMouseMove(new(runtime.WindowToFramebuffer(e.Position))); }
    private void AcceptMouseWheel(WindowMouseWheelEvent e) { if (AcceptsNativeEvents) OnMouseWheel(e); }
    private void AcceptMouseDown(WindowMouseButtonEvent e) { if (AcceptsNativeEvents) OnMouseDown(e); }
    private void AcceptMouseUp(WindowMouseButtonEvent e) { if (AcceptsNativeEvents) OnMouseUp(e); }
    private void AcceptKeyDown(WindowKeyEvent e) { if (AcceptsNativeEvents) OnKeyDown(e); }
    private void AcceptKeyUp(WindowKeyEvent e) { if (AcceptsNativeEvents) OnKeyUp(e); }
    private void AcceptTextInput(WindowTextInputEvent e) { if (AcceptsNativeEvents) OnTextInput(e); }

    private void AcceptFocus(bool focused)
    {
        runtime.AcceptFocus(focused);

        if (AcceptsNativeEvents)
            OnFocusChanged(focused);
    }

    private void AcceptGamepadConnection(int index, bool connected)
    {
        if (AcceptsNativeEvents)
            OnGamepadConnectionChanged(index, connected);
    }

    private void AcceptFilesDropped(WindowFileDropEvent e)
    {
        if (AcceptsNativeEvents)
            OnFilesDropped(e);
    }
}
