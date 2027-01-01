namespace AlvorKit;

internal sealed class FakeWindowHost : IWindowHost
{
    public event Action? Closing;
    public event Action<WindowFrameEvent>? UpdateFrame;
    public event Action<WindowFrameEvent>? RenderFrame;
    public event Action<WindowMouseButtonEvent>? MouseDown;
    public event Action<WindowMouseButtonEvent>? MouseUp;
    public event Action<WindowMouseWheelEvent>? MouseWheel;
    public event Action<WindowMouseMoveEvent>? MouseMove;
    public event Action<WindowKeyEvent>? KeyDown;
    public event Action<WindowKeyEvent>? KeyUp;
    public event Action<WindowPositionEvent>? Move;
    public event Action<WindowResizeEvent>? Resize;
    public event Action<WindowTextInputEvent>? TextInput;
    public event Action<bool>? FocusChanged;
    public event Action<int, bool>? GamepadConnectionChanged;
    public event Action<WindowFileDropEvent>? FilesDropped;

    public bool IsExiting { get; private set; }
    public bool IsFocused { get; init; } = true;
    public bool IsFullscreen { get; set; }
    public bool IsVisible { get; set; }
    public Vec2u ClientSize { get; set; }
    public Vec2u MonitorSize
    {
        get
        {
            if (ThrowOnMonitorSize)
                throw new InvalidOperationException("Monitor size is unavailable.");

            return new(1920u, 1080u);
        }
    }
    public float MonitorScale { get; init; } = 1f;
    public Vec2 MousePosition { get; set; }
    public WindowState WindowState { get; set; }
    public CursorMode CursorMode { get; set; }
    public CursorShape CursorShape { get; set; }
    public VSyncMode VSyncMode { get; set; }
    public int MaxFps { get; set; }
    public int BackgroundMaxFps { get; set; } = 30;
    public int MonitorIndex { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Clipboard { get; set; } = string.Empty;

    internal bool ThrowOnMonitorSize { get; init; }

    public void GetMonitors(List<MonitorInfo> destination)
    {
        destination.Clear();
        destination.Add(new("Primary", 0, Vec2i.Zero, ((int)MonitorSize.X, (int)MonitorSize.Y), 60, true));
    }

    public void Close()
    {
        IsExiting = true;
        Closing?.Invoke();
    }

    public void CancelClose() => IsExiting = false;

    public void SwapBuffers() { }

    public void Run() { }

    public bool TryGetGamepad(int index, out GamepadState state)
    {
        state = default;
        return false;
    }

    public bool TryGetGamepadInfo(int index, out GamepadInfo info)
    {
        info = new(index, false, false, string.Empty, string.Empty, GamepadGlyphStyle.Generic);
        return false;
    }

    public bool TryGetRawJoystick(
        int index, Span<float> axes, out int axisCount, Span<byte> buttons, out int buttonCount, Span<byte> hats, out int hatCount)
    {
        axisCount = 0;
        buttonCount = 0;
        hatCount = 0;
        return false;
    }

    public bool UpdateGamepadMappings(string mappings) => !string.IsNullOrWhiteSpace(mappings);

    public bool TryGetKeyName(Keys key, Span<char> destination, out int written)
    {
        written = 0;
        return false;
    }

    public WindowIconImage[] LastIcons { get; private set; } = [];

    public void SetIcon(Vec2u size, ReadOnlySpan<Vec4u8> pixels) { }

    public void SetIcons(ReadOnlySpan<WindowIconImage> images) => LastIcons = [.. images];

    internal void RaiseUpdate(double time = 0, double totalTime = 0) => UpdateFrame?.Invoke(new(time, totalTime));

    internal void RaiseRender(double time = 0, double totalTime = 0) => RenderFrame?.Invoke(new(time, totalTime));

    internal void RaiseMouseDown(MouseButton button) => MouseDown?.Invoke(new(button));

    internal void RaiseMouseUp(MouseButton button) => MouseUp?.Invoke(new(button));

    internal void RaiseMouseWheel(Vec2 offset) => MouseWheel?.Invoke(new(offset));

    internal void RaiseMouseMove(Vec2 position) => MouseMove?.Invoke(new(position));

    internal void RaiseKeyDown(Keys key, bool repeat = false) => KeyDown?.Invoke(new(key, repeat));

    internal void RaiseKeyUp(Keys key) => KeyUp?.Invoke(new(key, false));

    internal void RaiseMove(Vec2i position) => Move?.Invoke(new(position));

    internal void RaiseResize(Vec2u size) => Resize?.Invoke(new(size));

    internal void RaiseText(Rune rune) => TextInput?.Invoke(new(rune));

    internal void RaiseFocusChanged(bool focused) => FocusChanged?.Invoke(focused);

    internal void RaiseGamepadConnectionChanged(int slot, bool connected) => GamepadConnectionChanged?.Invoke(slot, connected);

    internal void RaiseFilesDropped(IReadOnlyList<string> paths) => FilesDropped?.Invoke(new(paths));
}
