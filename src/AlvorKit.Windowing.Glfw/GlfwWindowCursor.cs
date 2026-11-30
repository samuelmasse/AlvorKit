namespace AlvorKit;

/// <summary>Tracks requested and applied GLFW cursor mode, raw motion, and shape with focus-safe capture.</summary>
[ExcludeFromCodeCoverage]
internal class GlfwWindowCursor
{
    private readonly Glfw glfw;
    private readonly GlfwWindow window;
    private readonly GlfwCursorModes cursorModes = new();
    private readonly GlfwCursorShapes cursorShapes;
    private readonly bool rawMouseMotionSupported;
    private CursorMode requestedMode;
    private CursorMode appliedMode;
    private CursorShape shape;

    /// <summary>Gets the last requested AlvorKit cursor mode.</summary>
    internal CursorMode Mode => requestedMode;

    /// <summary>Gets the last requested visual cursor shape.</summary>
    internal CursorShape Shape => shape;

    /// <summary>Creates a cursor controller initialized from the window's current GLFW cursor mode.</summary>
    internal GlfwWindowCursor(Glfw glfw, GlfwWindow window)
    {
        this.glfw = glfw;
        this.window = window;
        cursorShapes = new(glfw);
        requestedMode = cursorModes.FromGlfw((GlfwCursorMode)glfw.GetInputMode(window, GlfwInputMode.Cursor));
        appliedMode = requestedMode;
        rawMouseMotionSupported = glfw.RawMouseMotionSupported();
    }

    /// <summary>Updates the requested cursor mode and applies capture only while the window is focused.</summary>
    internal void SetMode(CursorMode value, bool isFocused)
    {
        var requestedGlfw = cursorModes.ToGlfw(value);
        requestedMode = value;
        var effective = EffectiveMode(value, isFocused);
        ApplyMode(effective, effective == value ? requestedGlfw : cursorModes.ToGlfw(effective));
    }

    /// <summary>Reconciles native cursor capture with a focus change.</summary>
    internal void SyncFocus(bool isFocused)
    {
        var effective = EffectiveMode(requestedMode, isFocused);
        ApplyMode(effective, cursorModes.ToGlfw(effective));
    }

    /// <summary>Applies a platform standard cursor shape through GLFW.</summary>
    internal void SetShape(CursorShape value)
    {
        if (value == shape)
            return;

        var cursor = cursorShapes.Get(value);
        glfw.SetCursor(window, cursor);
        shape = value;
    }

    /// <summary>Releases standard cursor handles created for this window.</summary>
    internal void Dispose()
    {
        glfw.SetCursor(window, default);
        cursorShapes.Destroy();
    }

    private void ApplyMode(CursorMode effective, GlfwCursorMode glfwMode)
    {
        if (appliedMode == effective)
            return;

        glfw.SetInputMode(window, GlfwInputMode.Cursor, glfwMode);

        if (rawMouseMotionSupported)
            glfw.SetInputMode(window, GlfwInputMode.RawMouseMotion, effective == CursorMode.Disabled);

        appliedMode = effective;
    }

    private static CursorMode EffectiveMode(CursorMode requested, bool isFocused) =>
        !isFocused && requested is CursorMode.Disabled or CursorMode.Captured ? CursorMode.Normal : requested;
}
