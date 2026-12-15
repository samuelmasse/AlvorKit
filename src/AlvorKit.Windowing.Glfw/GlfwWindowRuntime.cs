namespace AlvorKit;

/// <summary>Owns direct GLFW operations for a wrapped window while <see cref="GlfwWindowHost"/> exposes the public contract.</summary>
[ExcludeFromCodeCoverage]
internal class GlfwWindowRuntime
{
    /// <summary>Default unfocused background frame-rate cap in frames per second.</summary>
    internal const int DefaultBackgroundMaxFps = 30;

    private readonly Glfw glfw;
    private readonly GlfwWindow window;
    private readonly IGraphicsPresenter presenter;
    private readonly GlfwWindowPump pump;
    private readonly GlfwWindowMode mode;
    private readonly GlfwWindowSizes sizes;
    private readonly GlfwWindowCursor cursor;
    private string title = string.Empty;
    private WindowFlags flags;

    /// <summary>Gets the GLFW API supplied to this runtime.</summary>
    internal Glfw Glfw => glfw;
    /// <summary>Gets the GLFW window handle supplied to this runtime.</summary>
    internal GlfwWindow Window => window;
    /// <summary>Gets whether GLFW reports the window should close.</summary>
    internal bool IsExiting => glfw.WindowShouldClose(window);
    /// <summary>Gets whether GLFW reports the window is focused.</summary>
    internal bool IsFocused => flags.IsFocused;
    /// <summary>Gets whether the runtime has placed the window in borderless fullscreen mode.</summary>
    internal bool IsFullscreen => mode.IsFullscreen;
    /// <summary>Gets the current monitor work area size in drawable pixels.</summary>
    internal Vec2u MonitorSize => sizes.MonitorWorkareaSize;
    /// <summary>Gets the window horizontal content scale.</summary>
    internal float MonitorScale => sizes.MonitorContentScale;
    /// <summary>Gets or sets the zero-based display index hosting the window.</summary>
    internal int MonitorIndex { get => mode.GetMonitorIndex(); set => mode.SetMonitorIndex(value); }
    /// <summary>Gets or sets whether the GLFW window is visible.</summary>
    internal bool IsVisible { get => flags.IsVisible; set => SetVisible(value); }
    /// <summary>Gets or sets the drawable client size.</summary>
    internal Vec2u ClientSize { get => sizes.FramebufferSize; set => sizes.Set(value); }
    /// <summary>Gets or sets the GLFW cursor position in drawable framebuffer coordinates.</summary>
    internal Vec2 MousePosition { get => GetMousePosition(); set => SetMousePosition(value); }
    /// <summary>Gets or sets the AlvorKit window state represented by GLFW calls.</summary>
    internal WindowState WindowState { get => mode.Current; set => mode.Set(value); }
    /// <summary>Gets or sets the AlvorKit cursor mode represented by GLFW input mode.</summary>
    internal CursorMode CursorMode { get => cursor.Mode; set => cursor.SetMode(value, flags.IsFocused); }
    /// <summary>Gets or sets the last requested visual cursor shape represented by a GLFW cursor handle.</summary>
    internal CursorShape CursorShape { get => cursor.Shape; set => cursor.SetShape(value); }
    /// <summary>Gets or sets the active presentation synchronization mode.</summary>
    internal VSyncMode VSyncMode { get => flags.VSyncMode; set => SetVSyncMode(value); }
    /// <summary>Gets or sets the foreground frame-rate cap in frames per second (0 disables capping).</summary>
    internal int MaxFps { get => flags.MaxFps; set => flags.MaxFps = Math.Max(0, value); }
    /// <summary>Gets or sets the unfocused background frame-rate cap in frames per second (0 matches foreground).</summary>
    internal int BackgroundMaxFps { get => flags.BackgroundMaxFps; set => flags.BackgroundMaxFps = Math.Max(0, value); }
    /// <summary>Gets or sets the last requested window title.</summary>
    internal string Title { get => title; set => SetTitle(value); }
    /// <summary>Gets or sets the GLFW clipboard text for this window.</summary>
    internal string Clipboard
    {
        get { glfw.GetClipboardString(window, out var value); return value ?? string.Empty; }
        set => glfw.SetClipboardString(window, value);
    }

    /// <summary>Creates a runtime bridge for a GLFW API instance, window handle, and graphics presenter.</summary>
    internal GlfwWindowRuntime(Glfw glfw, GlfwWindow window, IGraphicsPresenter presenter)
    {
        this.glfw = glfw;
        this.window = window;
        this.presenter = presenter;
        pump = new(glfw, window);
        mode = new(glfw, window);
        sizes = new(glfw, window);
        cursor = new(glfw, window);
        flags.IsFocused = glfw.GetWindowAttrib(window, GlfwWindowHint.Focused) != 0;
        flags.IsVisible = glfw.GetWindowAttrib(window, GlfwWindowHint.Visible) != 0;
        flags.VSyncMode = VSyncMode.Off;
        flags.BackgroundMaxFps = DefaultBackgroundMaxFps;
    }

    /// <summary>Populates <paramref name="destination"/> with all currently connected monitors.</summary>
    internal void GetMonitors(List<MonitorInfo> destination) => mode.GetMonitors(destination);
    /// <summary>Marks the GLFW window for closing.</summary>
    internal void Close() => glfw.SetWindowShouldClose(window, true);
    /// <summary>Presents the current frame through the configured graphics presenter.</summary>
    internal void SwapBuffers() => presenter.Present();

    /// <summary>Reads the state of a GLFW gamepad slot.</summary>
    internal bool TryGetGamepad(int index, out GamepadState state)
    {
        state = default;

        if ((uint)index > (uint)GlfwJoystick.Last || !glfw.GetGamepadState(index, out var gamepad))
            return false;

        var buttons = GamepadButtons.None;

        for (var i = 0; i <= (int)GlfwGamepadButton.Last; i++)
        {
            if (gamepad.Buttons[i] != 0)
                buttons |= (GamepadButtons)(1 << i);
        }

        state = new(
            buttons,
            (gamepad.Axes[(int)GlfwGamepadAxis.LeftX], gamepad.Axes[(int)GlfwGamepadAxis.LeftY]),
            (gamepad.Axes[(int)GlfwGamepadAxis.RightX], gamepad.Axes[(int)GlfwGamepadAxis.RightY]),
            gamepad.Axes[(int)GlfwGamepadAxis.LeftTrigger],
            gamepad.Axes[(int)GlfwGamepadAxis.RightTrigger]);
        return true;
    }

    /// <summary>Applies a single RGBA icon image through GLFW.</summary>
    internal unsafe void SetIcon(Vec2u size, ReadOnlySpan<Vec4u8> pixels)
    {
        if (pixels.Length != ((int)(size.X * size.Y)))
            throw new ArgumentException("Icon pixels must be width * height RGBA values.", nameof(pixels));

        fixed (Vec4u8* data = pixels)
        {
            var image = new GlfwImage { Width = (int)size.X, Height = (int)size.Y, Pixels = (nint)data };
            glfw.SetWindowIcon(window, 1, &image);
        }
    }

    /// <summary>Applies one or more multi-resolution RGBA icon candidates through GLFW.</summary>
    internal unsafe void SetIcons(ReadOnlySpan<WindowIconImage> images)
    {
        if (images.IsEmpty)
            throw new ArgumentException("At least one icon image is required.", nameof(images));

        var handles = new MemoryHandle[images.Length];
        var native = new GlfwImage[images.Length];

        try
        {
            for (var i = 0; i < images.Length; i++)
            {
                var size = images[i].Size;
                var pixels = images[i].Pixels;

                if (size.X == 0 || size.Y == 0 || pixels.Length != (int)(size.X * size.Y))
                    throw new ArgumentException("Icon pixels must be width * height RGBA values.", nameof(images));

                handles[i] = pixels.Pin();
                native[i] = new() { Width = (int)size.X, Height = (int)size.Y, Pixels = (nint)handles[i].Pointer };
            }

            fixed (GlfwImage* ptr = native)
                glfw.SetWindowIcon(window, native.Length, ptr);
        }
        finally
        {
            for (var i = 0; i < handles.Length; i++)
                handles[i].Dispose();
        }
    }

    /// <summary>Releases cursor and timer resources created by this runtime.</summary>
    internal void Dispose()
    {
        if (flags.Disposed)
            return;

        flags.Disposed = true;
        pump.Dispose();
        cursor.Dispose();
    }

    /// <summary>Runs the GLFW polling loop with precision frame pacing.</summary>
    internal void Run(
        Action beforePollEvents, Action afterPollEvents, Action<WindowFrameEvent> updateFrame, Action<WindowFrameEvent> renderFrame) =>
        pump.Run(beforePollEvents, afterPollEvents, updateFrame, renderFrame, ResolvePacingTarget);

    private FramePacingTarget ResolvePacingTarget() =>
        FramePacingTarget.Resolve(flags.IsFocused, flags.MaxFps, flags.BackgroundMaxFps, flags.VSyncMode, mode);

    /// <summary>Clears a native close request that was discarded during an exclusive reservation.</summary>
    internal void CancelClose() => glfw.SetWindowShouldClose(window, false);
    /// <summary>Accepts a GLFW focus callback, updates cached focus state, and reconciles cursor capture.</summary>
    internal void AcceptFocus(bool value) { flags.IsFocused = value; cursor.SyncFocus(value); }
    /// <summary>Accepts a GLFW iconify callback and updates the cached observed window state.</summary>
    internal void AcceptIconify(bool value) => mode.AcceptIconify(value);
    /// <summary>Accepts a GLFW maximize callback and updates the cached observed window state.</summary>
    internal void AcceptMaximize(bool value) => mode.AcceptMaximize(value);
    /// <summary>Invalidates cached monitor placement and refresh rate after move or resize events.</summary>
    internal void InvalidateMonitorCache() => mode.InvalidateMonitorCache();
    /// <summary>Converts GLFW window coordinates to drawable framebuffer coordinates.</summary>
    internal Vec2 WindowToFramebuffer(Vec2 value) => sizes.WindowToFramebuffer(value);

    private Vec2 GetMousePosition()
    {
        glfw.GetCursorPos(window, out var x, out var y);
        return sizes.WindowToFramebuffer(new((float)x, (float)y));
    }

    private void SetMousePosition(Vec2 value)
    {
        if (!flags.IsFocused)
            return;

        var position = sizes.FramebufferToWindow(value);
        glfw.SetCursorPos(window, position.X, position.Y);
    }

    private void SetVisible(bool value)
    {
        if (flags.IsVisible == value)
            return;

        if (value)
            glfw.ShowWindow(window);
        else
        {
            glfw.HideWindow(window);
            flags.IsFocused = false;
            cursor.SyncFocus(false);
        }

        flags.IsVisible = value;
    }

    private void SetVSyncMode(VSyncMode value)
    {
        if (!Enum.IsDefined(value))
            throw new ArgumentOutOfRangeException(nameof(value), value, "VSync mode must be a defined value.");
        if (flags.HasAppliedVSync && flags.VSyncMode == value)
            return;

        presenter.SetVSyncMode(value);
        flags.VSyncMode = value;
        flags.HasAppliedVSync = true;
    }

    private void SetTitle(string value)
    {
        if (title == value)
            return;

        glfw.SetWindowTitle(window, value);
        title = value;
    }

    private struct WindowFlags
    {
        public bool IsFocused, IsVisible, Disposed, HasAppliedVSync;
        public VSyncMode VSyncMode;
        public int MaxFps, BackgroundMaxFps;
    }
}
