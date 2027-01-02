namespace AlvorKit;

/// <summary>Scriptable no-GLFW <see cref="IWindowHost"/> driving headless <see cref="UiRuntime"/> frames in workbench tests.</summary>
internal class HeadlessWindowHost : IWindowHost
{
    private HostState state = new()
    {
        IsFocused = true,
        ClientSize = new(1280u, 720u),
        MonitorSize = new(1920u, 1080u),
        MonitorScale = 1f,
        Title = "HeadlessWorkbench",
        Clipboard = string.Empty,
    };

    /// <inheritdoc />
    public bool IsExiting => state.IsExiting;
    /// <inheritdoc />
    public bool IsFocused => state.IsFocused;
    /// <inheritdoc />
    public bool IsFullscreen => false;
    /// <inheritdoc />
    public Vec2u MonitorSize => state.MonitorSize;
    /// <inheritdoc />
    public float MonitorScale => state.MonitorScale;

    /// <inheritdoc />
    public bool IsVisible { get => state.IsVisible; set => state.IsVisible = value; }
    /// <inheritdoc />
    public Vec2u ClientSize { get => state.ClientSize; set => state.ClientSize = value; }
    /// <inheritdoc />
    public int MonitorIndex { get => state.MonitorIndex; set => state.MonitorIndex = value; }
    /// <inheritdoc />
    public Vec2 MousePosition { get => state.MousePosition; set => state.MousePosition = value; }
    /// <inheritdoc />
    public WindowState WindowState { get => state.WindowState; set => state.WindowState = value; }
    /// <inheritdoc />
    public CursorMode CursorMode { get => state.CursorMode; set => state.CursorMode = value; }
    /// <inheritdoc />
    public CursorShape CursorShape { get => state.CursorShape; set => state.CursorShape = value; }
    /// <inheritdoc />
    public VSyncMode VSyncMode { get => state.VSyncMode; set => state.VSyncMode = value; }
    /// <inheritdoc />
    public int MaxFps { get => state.MaxFps; set => state.MaxFps = value; }
    /// <inheritdoc />
    public int BackgroundMaxFps { get => state.BackgroundMaxFps; set => state.BackgroundMaxFps = value; }
    /// <inheritdoc />
    public string Title { get => state.Title; set => state.Title = value; }
    /// <inheritdoc />
    public string Clipboard { get => state.Clipboard; set => state.Clipboard = value; }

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
    public void GetMonitors(List<MonitorInfo> destination)
    {
        destination.Clear();
        destination.Add(new("Headless", 0, Vec2i.Zero, ((int)state.MonitorSize.X, (int)state.MonitorSize.Y), 60, true));
    }

    /// <inheritdoc />
    public void Close()
    {
        state.IsExiting = true;
        Closing?.Invoke();
    }

    /// <inheritdoc />
    public void CancelClose() => state.IsExiting = false;

    /// <inheritdoc />
    public void SwapBuffers() { }

    /// <inheritdoc />
    public void Run() { }

    /// <inheritdoc />
    public bool TryGetGamepad(int index, out GamepadState gamepadState)
    {
        gamepadState = default;
        return false;
    }

    /// <inheritdoc />
    public bool TryGetGamepadInfo(int index, out GamepadInfo info)
    {
        info = new(index, false, false, string.Empty, string.Empty, GamepadGlyphStyle.Generic);
        return false;
    }

    /// <inheritdoc />
    public bool TryGetRawJoystick(
        int index, Span<float> axes, out int axisCount, Span<byte> buttons, out int buttonCount, Span<byte> hats, out int hatCount)
    {
        axisCount = 0;
        buttonCount = 0;
        hatCount = 0;
        return false;
    }

    /// <inheritdoc />
    public bool UpdateGamepadMappings(string mappings) => !string.IsNullOrWhiteSpace(mappings);

    /// <inheritdoc />
    public bool TryGetKeyName(Keys key, Span<char> destination, out int written)
    {
        written = 0;
        return false;
    }

    /// <inheritdoc />
    public void SetIcon(Vec2u size, ReadOnlySpan<Vec4u8> pixels) { }

    /// <inheritdoc />
    public void SetIcons(ReadOnlySpan<WindowIconImage> images) { }

    internal void RaiseUpdate(double dt) => UpdateFrame?.Invoke(new(dt, dt));
    internal void RaiseRender(double dt) => RenderFrame?.Invoke(new(dt, dt));
    internal void RaiseMouseMove(Vec2 pos) { state.MousePosition = pos; MouseMove?.Invoke(new(pos)); }
    internal void RaiseMouseDown(MouseButton button) => MouseDown?.Invoke(new(button));
    internal void RaiseMouseUp(MouseButton button) => MouseUp?.Invoke(new(button));
    internal void RaiseKeyDown(Keys key) => KeyDown?.Invoke(new(key, false));
    internal void RaiseKeyUp(Keys key) => KeyUp?.Invoke(new(key, false));
    internal void SuppressUnusedEventWarnings()
    {
        MouseWheel?.Invoke(new(Vec2.Zero));
        Move?.Invoke(new(Vec2i.Zero));
        Resize?.Invoke(new(state.ClientSize));
        TextInput?.Invoke(new(new Rune('a')));
        FocusChanged?.Invoke(true);
        GamepadConnectionChanged?.Invoke(0, false);
        FilesDropped?.Invoke(new([]));
    }

    private struct HostState
    {
        public Vec2u ClientSize;
        public Vec2u MonitorSize;
        public Vec2 MousePosition;
        public string Title;
        public string Clipboard;
        public float MonitorScale;
        public int MonitorIndex;
        public int MaxFps;
        public int BackgroundMaxFps;
        public WindowState WindowState;
        public CursorMode CursorMode;
        public CursorShape CursorShape;
        public VSyncMode VSyncMode;
        public bool IsExiting;
        public bool IsFocused;
        public bool IsVisible;
    }
}
