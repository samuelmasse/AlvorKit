namespace AlvorKit;

/// <summary>Window session contract used by the AlvorKit window loop.</summary>
public interface IWindowHost
{
    /// <summary>Raised when the host asks the window to close.</summary>
    event Action? Closing;

    /// <summary>Raised before a logical update step.</summary>
    event Action<WindowFrameEvent>? UpdateFrame;

    /// <summary>Raised before a render step.</summary>
    event Action<WindowFrameEvent>? RenderFrame;

    /// <summary>Raised when a mouse button becomes pressed.</summary>
    event Action<WindowMouseButtonEvent>? MouseDown;

    /// <summary>Raised when a mouse button is released.</summary>
    event Action<WindowMouseButtonEvent>? MouseUp;

    /// <summary>Raised when the mouse wheel moves.</summary>
    event Action<WindowMouseWheelEvent>? MouseWheel;

    /// <summary>Raised when the cursor moves.</summary>
    event Action<WindowMouseMoveEvent>? MouseMove;

    /// <summary>Raised when a key becomes pressed or repeats.</summary>
    event Action<WindowKeyEvent>? KeyDown;

    /// <summary>Raised when a key is released.</summary>
    event Action<WindowKeyEvent>? KeyUp;

    /// <summary>Raised when the hosted window moves.</summary>
    event Action<WindowPositionEvent>? Move;

    /// <summary>Raised when the drawable client size changes.</summary>
    event Action<WindowResizeEvent>? Resize;

    /// <summary>Raised when text input is entered.</summary>
    event Action<WindowTextInputEvent>? TextInput;

    /// <summary>Raised when the hosted window gains or loses input focus.</summary>
    event Action<bool>? FocusChanged;

    /// <summary>Raised when a controller slot connects or disconnects.</summary>
    event Action<int, bool>? GamepadConnectionChanged;

    /// <summary>Raised when one or more file or directory paths are dropped onto the window.</summary>
    event Action<WindowFileDropEvent>? FilesDropped;

    /// <summary>Gets whether the hosted window is closing or closed.</summary>
    bool IsExiting { get; }

    /// <summary>Gets whether the hosted window currently has input focus.</summary>
    bool IsFocused { get; }

    /// <summary>Gets whether the hosted window is currently borderless fullscreen.</summary>
    bool IsFullscreen { get; }

    /// <summary>Gets or sets whether the hosted window is visible.</summary>
    bool IsVisible { get; set; }

    /// <summary>Gets or sets the drawable client size.</summary>
    Vec2u ClientSize { get; set; }

    /// <summary>Gets the current monitor work-area size in drawable pixels.</summary>
    Vec2u MonitorSize { get; }

    /// <summary>Gets the window horizontal content scale.</summary>
    float MonitorScale { get; }

    /// <summary>Gets or sets the zero-based display index hosting this window.</summary>
    int MonitorIndex { get; set; }

    /// <summary>Gets or sets the current cursor position in drawable client coordinates.</summary>
    Vec2 MousePosition { get; set; }

    /// <summary>Gets or sets the high-level window state.</summary>
    WindowState WindowState { get; set; }

    /// <summary>Gets or sets the cursor capture and visibility mode.</summary>
    CursorMode CursorMode { get; set; }

    /// <summary>Gets or sets the requested visual cursor shape.</summary>
    CursorShape CursorShape { get; set; }

    /// <summary>Gets or sets the active presentation synchronization mode.</summary>
    VSyncMode VSyncMode { get; set; }

    /// <summary>Gets or sets the foreground frame-rate cap in frames per second (0 disables capping).</summary>
    int MaxFps { get; set; }

    /// <summary>Gets or sets the unfocused background frame-rate cap in frames per second (0 matches foreground).</summary>
    int BackgroundMaxFps { get; set; }

    /// <summary>Gets or sets the window title.</summary>
    string Title { get; set; }

    /// <summary>Gets or sets the clipboard text for this window.</summary>
    string Clipboard { get; set; }

    /// <summary>Populates <paramref name="destination"/> with all currently connected monitors.</summary>
    void GetMonitors(List<MonitorInfo> destination);

    /// <summary>Requests that the window close.</summary>
    void Close();

    /// <summary>Cancels a pending native close request so the host loop continues running.</summary>
    void CancelClose();

    /// <summary>Swaps the front and back graphics buffers.</summary>
    void SwapBuffers();

    /// <summary>Runs the host event loop until the window exits.</summary>
    void Run();

    /// <summary>Reads the current polled state of a gamepad slot.</summary>
    bool TryGetGamepad(int index, out GamepadState state);

    /// <summary>Reads identity and glyph metadata for a connected controller slot.</summary>
    bool TryGetGamepadInfo(int index, out GamepadInfo info);

    /// <summary>Reads raw unmapped joystick axes, buttons, and hats into caller-supplied buffers.</summary>
    bool TryGetRawJoystick(
        int index,
        Span<float> axes,
        out int axisCount,
        Span<byte> buttons,
        out int buttonCount,
        Span<byte> hats,
        out int hatCount);

    /// <summary>Applies SDL GameControllerDB-format mapping text to the host input layer.</summary>
    bool UpdateGamepadMappings(string mappings);

    /// <summary>Writes the localized OS keyboard-layout display label for <paramref name="key"/> into <paramref name="destination"/>.</summary>
    bool TryGetKeyName(Keys key, Span<char> destination, out int written);

    /// <summary>Sets the window icon from RGBA pixels arranged left-to-right, top-to-bottom.</summary>
    void SetIcon(Vec2u size, ReadOnlySpan<Vec4u8> pixels);

    /// <summary>Sets the window icon from one or more multi-resolution RGBA candidate images.</summary>
    void SetIcons(ReadOnlySpan<WindowIconImage> images);
}
