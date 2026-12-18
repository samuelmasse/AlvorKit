namespace AlvorKit;

/// <summary>Registers GLFW callbacks and translates their payloads into AlvorKit window events.</summary>
[ExcludeFromCodeCoverage]
internal class GlfwWindowCallbacks(
    Glfw glfw,
    GlfwWindow window,
    Action closing,
    Action<WindowPositionEvent> move,
    Action<WindowResizeEvent> resize,
    Action<WindowMouseMoveEvent> mouseMove,
    Action<WindowMouseWheelEvent> mouseWheel,
    Action<WindowMouseButtonEvent> mouseDown,
    Action<WindowMouseButtonEvent> mouseUp,
    Action<WindowKeyEvent> keyDown,
    Action<WindowKeyEvent> keyUp,
    Action<bool> focus,
    Action<bool> iconify,
    Action<bool> maximize,
    Action<WindowTextInputEvent> textInput,
    Action<int, bool> gamepadConnection,
    Action<WindowFileDropEvent> filesDropped)
{
    /// <summary>Installs the callbacks used by <see cref="GlfwWindowHost"/>.</summary>
    internal void Register()
    {
        glfw.SetWindowCloseCallback(window, (_) => closing());
        glfw.SetWindowPosCallback(window, (_, x, y) => move(new((x, y))));
        glfw.SetFramebufferSizeCallback(window, (_, width, height) => resize(new(((uint)width, (uint)height))));
        glfw.SetWindowFocusCallback(window, (_, focused) => focus(focused != 0));
        glfw.SetWindowIconifyCallback(window, (_, iconified) => iconify(iconified != 0));
        glfw.SetWindowMaximizeCallback(window, (_, maximized) => maximize(maximized != 0));
        glfw.SetCursorPosCallback(window, (_, x, y) => mouseMove(new(((float)x, (float)y))));
        glfw.SetScrollCallback(window, (_, x, y) => mouseWheel(new(((float)x, (float)y))));
        glfw.SetMouseButtonCallback(window, (_, button, action, _) => AcceptMouseButton(button, action));
        glfw.SetKeyCallback(window, (_, key, scancode, action, mods) => AcceptKey(key, scancode, action, mods));
        glfw.SetCharCallback(window, (_, codepoint) => textInput(new(new((int)codepoint))));
        glfw.SetJoystickCallback((jid, connection) => gamepadConnection((int)jid, connection == GlfwConnectionEvent.Connected));
        glfw.SetDropCallback(window, AcceptDrop);
    }

    private void AcceptMouseButton(GlfwMouseButton button, GlfwInputAction action)
    {
        var mapped = (MouseButton)(int)button;

        if (action == GlfwInputAction.Press)
            mouseDown(new(mapped));
        else if (action == GlfwInputAction.Release)
            mouseUp(new(mapped));
    }

    private void AcceptKey(GlfwKey key, int scancode, GlfwInputAction action, GlfwKeyModifier mods)
    {
        var mapped = (Keys)(int)key;
        var mappedMods = (KeyModifiers)(int)mods;

        if (action == GlfwInputAction.Press || action == GlfwInputAction.Repeat)
            keyDown(new(mapped, scancode, mappedMods, action == GlfwInputAction.Repeat));
        else if (action == GlfwInputAction.Release)
            keyUp(new(mapped, scancode, mappedMods, false));
    }

    private unsafe void AcceptDrop(GlfwWindow _, int pathCount, nint paths)
    {
        if (pathCount <= 0 || paths == 0)
            return;

        var raw = (nint*)paths;
        var list = new string[pathCount];
        var written = 0;

        for (var i = 0; i < pathCount; i++)
        {
            var value = Marshal.PtrToStringUTF8(raw[i]);

            if (!string.IsNullOrEmpty(value))
                list[written++] = value;
        }

        if (written == 0)
            return;

        filesDropped(new(written == pathCount ? list : list[..written]));
    }
}
