namespace AlvorKit;

/// <summary>Scriptable host used by <c>AlvorKit.Input.Test</c> to drive keyboard, mouse, gamepad, and layout-label scenarios.</summary>
internal class InputTestWindowHost : IWindowHost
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
    public bool IsFocused { get; set; } = true;
    public bool IsFullscreen { get; set; }
    public bool IsVisible { get; set; } = true;
    public Vec2u ClientSize { get; set; } = new(1280u, 720u);
    public Vec2u MonitorSize { get; set; } = new(1920u, 1080u);
    public float MonitorScale { get; set; } = 1f;
    public int MonitorIndex { get; set; }
    public Vec2 MousePosition { get; set; }
    public WindowState WindowState { get; set; }
    public CursorMode CursorMode { get; set; }
    public CursorShape CursorShape { get; set; }
    public VSyncMode VSyncMode { get; set; }
    public int MaxFps { get; set; }
    public int BackgroundMaxFps { get; set; } = 30;
    public string Title { get; set; } = string.Empty;
    public string Clipboard { get; set; } = string.Empty;
    public GamepadState?[] Gamepads { get; } = new GamepadState?[16];
    public GamepadInfo?[] GamepadInfos { get; } = new GamepadInfo?[16];
    public RawJoystickState?[] RawJoysticks { get; } = new RawJoystickState?[16];
    public Dictionary<Keys, string> KeyNames { get; } = [];

    public void GetMonitors(List<MonitorInfo> destination)
    {
        destination.Clear();
        destination.Add(new("Primary", 0, Vec2i.Zero, (1920, 1080), 60, true));
    }

    public void Close() { IsExiting = true; Closing?.Invoke(); }
    public void CancelClose() => IsExiting = false;
    public void SwapBuffers() { }
    public void Run() { }
    public void SetIcon(Vec2u size, ReadOnlySpan<Vec4u8> pixels) { }
    public void SetIcons(ReadOnlySpan<WindowIconImage> images) { }
    public bool UpdateGamepadMappings(string mappings) => !string.IsNullOrWhiteSpace(mappings);

    public bool TryGetGamepad(int index, out GamepadState state)
    {
        state = Gamepads[index] ?? default;
        return Gamepads[index].HasValue;
    }

    public bool TryGetGamepadInfo(int index, out GamepadInfo info)
    {
        if (GamepadInfos[index].HasValue)
        {
            info = GamepadInfos[index]!.Value;
            return true;
        }

        if (Gamepads[index].HasValue)
        {
            info = new(index, true, true, $"Xbox Pad {index}", $"XBOX-{index:D2}", GamepadGlyphStyle.Xbox);
            return true;
        }

        info = new(index, false, false, string.Empty, string.Empty, GamepadGlyphStyle.Generic);
        return false;
    }

    public bool TryGetRawJoystick(
        int index, Span<float> axes, out int axisCount, Span<byte> buttons, out int buttonCount, Span<byte> hats, out int hatCount)
    {
        if ((uint)index < (uint)RawJoysticks.Length && RawJoysticks[index] is { } raw)
        {
            axisCount = Math.Min(axes.Length, raw.Axes.Length);
            buttonCount = Math.Min(buttons.Length, raw.Buttons.Length);
            hatCount = Math.Min(hats.Length, raw.Hats.Length);
            raw.Axes.AsSpan(0, axisCount).CopyTo(axes);
            raw.Buttons.AsSpan(0, buttonCount).CopyTo(buttons);
            raw.Hats.AsSpan(0, hatCount).CopyTo(hats);
            return true;
        }

        axisCount = 0;
        buttonCount = 0;
        hatCount = 0;
        return false;
    }

    public readonly record struct RawJoystickState(float[] Axes, byte[] Buttons, byte[] Hats);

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

    public void RaiseKeyDown(Keys key, bool repeat = false) => KeyDown?.Invoke(new(key, repeat));
    public void RaiseKeyUp(Keys key) => KeyUp?.Invoke(new(key, false));
    public void RaiseMouseDown(MouseButton button) => MouseDown?.Invoke(new(button));
    public void RaiseMouseUp(MouseButton button) => MouseUp?.Invoke(new(button));
    public void RaiseMouseWheel(Vec2 offset) => MouseWheel?.Invoke(new(offset));
    public void RaiseMouseMove(Vec2 pos) { MousePosition = pos; MouseMove?.Invoke(new(pos)); }
    public void RaiseFocus(bool focused) { IsFocused = focused; FocusChanged?.Invoke(focused); }
    public void RaiseGamepadConnection(int slot, bool connected) => GamepadConnectionChanged?.Invoke(slot, connected);
    public void RaiseUpdate(double dt = 0.016) => UpdateFrame?.Invoke(new(dt, dt));
    public void RaiseRender(double dt = 0.016) => RenderFrame?.Invoke(new(dt, dt));
    public void RaiseMove(Vec2i pos) => Move?.Invoke(new(pos));
    public void RaiseResize(Vec2u size) => Resize?.Invoke(new(size));
    public void RaiseText(Rune rune) => TextInput?.Invoke(new(rune));
    public void RaiseFilesDropped(IReadOnlyList<string> paths) => FilesDropped?.Invoke(new(paths));
}
