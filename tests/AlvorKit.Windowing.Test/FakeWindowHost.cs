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

    public bool IsExiting { get; set; }
    public bool IsFocused { get; set; }
    public bool IsFullscreen { get; set; }
    public bool IsVisible { get; set; }
    public Vec2u ClientSize { get; set; }
    public Vec2u MonitorSize { get; set; } = new(1920u, 1080u);
    public float MonitorScale { get; set; } = 1f;
    public Vec2 MousePosition { get; set; }
    public WindowState WindowState { get; set; }
    public CursorMode CursorMode { get; set; }
    public CursorShape CursorShape { get; set; }
    public VSyncMode VSyncMode { get; set; }
    public int MaxFps { get; set; }
    public int BackgroundMaxFps { get; set; } = 30;
    public int MonitorIndex { get; set; }
    public List<MonitorInfo> Monitors { get; } = [new("Primary", 0, Vec2i.Zero, (1920, 1080), 60, true)];
    public string Title { get; set; } = string.Empty;
    public string Clipboard { get; set; } = string.Empty;
    public int CloseCount { get; private set; }
    public int SwapBuffersCount { get; private set; }
    public int RunCount { get; private set; }
    public GamepadState?[] GamepadStates { get; } = new GamepadState?[16];
    public GamepadInfo?[] GamepadInfos { get; } = new GamepadInfo?[16];
    public Dictionary<Keys, string> KeyNames { get; } = [];
    public string? LastGamepadMappings { get; private set; }
    public float[] RawAxes { get; set; } = [];
    public byte[] RawButtons { get; set; } = [];
    public byte[] RawHats { get; set; } = [];
    public bool RawConnected { get; set; }
    public int SetIconCount { get; private set; }
    public Vec2u LastIconSize { get; private set; }
    public Vec4u8[] LastIconPixels { get; private set; } = [];
    public WindowIconImage[] LastIcons { get; private set; } = [];

    public void GetMonitors(List<MonitorInfo> destination)
    {
        destination.Clear();
        destination.AddRange(Monitors);
    }

    public void Close()
    {
        CloseCount++;
        IsExiting = true;
        Closing?.Invoke();
    }

    public void CancelClose() => IsExiting = false;

    public void SwapBuffers() => SwapBuffersCount++;

    public void Run() => RunCount++;

    public bool TryGetGamepad(int index, out GamepadState state)
    {
        state = GamepadStates[index] ?? default;
        return GamepadStates[index].HasValue;
    }

    public bool TryGetGamepadInfo(int index, out GamepadInfo info)
    {
        if (GamepadInfos[index].HasValue)
        {
            info = GamepadInfos[index]!.Value;
            return true;
        }

        if (GamepadStates[index].HasValue)
        {
            info = new(index, true, true, $"Fake Pad {index}", $"FAKE-{index:D2}", GamepadGlyphStyle.Xbox);
            return true;
        }

        info = new(index, false, false, string.Empty, string.Empty, GamepadGlyphStyle.Generic);
        return false;
    }

    public bool TryGetRawJoystick(
        int index, Span<float> axes, out int axisCount, Span<byte> buttons, out int buttonCount, Span<byte> hats, out int hatCount)
    {
        if (!RawConnected || index != 0)
        {
            axisCount = 0;
            buttonCount = 0;
            hatCount = 0;
            return false;
        }

        axisCount = Math.Min(RawAxes.Length, axes.Length);
        RawAxes.AsSpan(0, axisCount).CopyTo(axes);
        buttonCount = Math.Min(RawButtons.Length, buttons.Length);
        RawButtons.AsSpan(0, buttonCount).CopyTo(buttons);
        hatCount = Math.Min(RawHats.Length, hats.Length);
        RawHats.AsSpan(0, hatCount).CopyTo(hats);
        return true;
    }

    public bool UpdateGamepadMappings(string mappings)
    {
        LastGamepadMappings = mappings;
        return !string.IsNullOrWhiteSpace(mappings);
    }

    public bool TryGetKeyName(Keys key, Span<char> destination, out int written)
    {
        if (KeyNames.TryGetValue(key, out var custom) && custom.Length <= destination.Length)
        {
            custom.AsSpan().CopyTo(destination);
            written = custom.Length;
            return true;
        }

        var ch = key switch
        {
            >= Keys.A and <= Keys.Z => (char)('a' + ((int)key - (int)Keys.A)),
            >= Keys.D0 and <= Keys.D9 => (char)('0' + ((int)key - (int)Keys.D0)),
            Keys.Minus => '-',
            Keys.Equal => '=',
            Keys.Comma => ',',
            Keys.Period => '.',
            Keys.Slash => '/',
            Keys.GraveAccent => '`',
            _ => '\0'
        };

        if (ch == '\0' || destination.IsEmpty)
        {
            written = 0;
            return false;
        }

        destination[0] = ch;
        written = 1;
        return true;
    }

    public void SetIcon(Vec2u size, ReadOnlySpan<Vec4u8> pixels)
    {
        SetIconCount++;
        LastIconSize = size;
        LastIconPixels = pixels.ToArray();
    }

    public void SetIcons(ReadOnlySpan<WindowIconImage> images)
    {
        SetIconCount++;
        LastIcons = [.. images];
    }

    public void RaiseClosing() => Closing?.Invoke();

    public void RaiseUpdate(double time = 0, double totalTime = 0) => UpdateFrame?.Invoke(new(time, totalTime));

    public void RaiseRender(double time = 0, double totalTime = 0) => RenderFrame?.Invoke(new(time, totalTime));

    public void RaiseMouseDown(MouseButton button) => MouseDown?.Invoke(new(button));

    public void RaiseMouseUp(MouseButton button) => MouseUp?.Invoke(new(button));

    public void RaiseMouseWheel(Vec2 offset) => MouseWheel?.Invoke(new(offset));

    public void RaiseMouseMove(Vec2 position) => MouseMove?.Invoke(new(position));

    public void RaiseKeyDown(Keys key, bool repeat = false) => KeyDown?.Invoke(new(key, repeat));

    public void RaiseKeyUp(Keys key) => KeyUp?.Invoke(new(key, false));

    public void RaiseMove(Vec2i position) => Move?.Invoke(new(position));

    public void RaiseResize(Vec2u size) => Resize?.Invoke(new(size));

    public void RaiseText(Rune rune) => TextInput?.Invoke(new(rune));

    public void RaiseFocusChanged(bool focused)
    {
        IsFocused = focused;
        FocusChanged?.Invoke(focused);
    }

    public void RaiseGamepadConnectionChanged(int index, bool connected) => GamepadConnectionChanged?.Invoke(index, connected);

    public void RaiseFilesDropped(IReadOnlyList<string> paths) => FilesDropped?.Invoke(new(paths));
}
