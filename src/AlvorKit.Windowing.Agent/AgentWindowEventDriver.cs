namespace AlvorKit;

/// <summary>Raises deterministic agent window events while updating owned simulated state.</summary>
internal class AgentWindowEventDriver(
    AgentWindowState state,
    Action closing,
    Action<WindowFrameEvent> updateFrame,
    Action<WindowFrameEvent> renderFrame,
    Action<WindowKeyEvent> keyDown,
    Action<WindowKeyEvent> keyUp,
    Action<WindowMouseButtonEvent> mouseDown,
    Action<WindowMouseButtonEvent> mouseUp,
    Action<WindowMouseMoveEvent> mouseMove,
    Action<WindowMouseWheelEvent> mouseWheel,
    Action<WindowTextInputEvent> textInput,
    Action<WindowResizeEvent> resize,
    Action<WindowPositionEvent> move,
    Action<Vec2u> setClientSize,
    Action<bool> focusChanged,
    Action<int, bool> gamepadConnectionChanged,
    Action<WindowFileDropEvent> filesDropped,
    Action<double>? afterUpdate)
{
    /// <summary>Closes the simulated window and raises the closing event once.</summary>
    internal void Close() { if (state.TryClose()) closing(); }

    /// <summary>Injects a key press into the next exact agent-controlled frame.</summary>
    internal void PressKey(Keys key)
    {
        state.Input.PressKey(key);
        keyDown(new(key, false));
    }

    /// <summary>Injects a key repeat into the next exact agent-controlled frame.</summary>
    internal void RepeatKey(Keys key)
    {
        state.Input.PressKey(key);
        keyDown(new(key, true));
    }

    /// <summary>Injects a key release into the next exact agent-controlled frame.</summary>
    internal void ReleaseKey(Keys key)
    {
        state.Input.ReleaseKey(key);
        keyUp(new(key, false));
    }

    /// <summary>Injects a mouse button press into the next exact agent-controlled frame.</summary>
    internal void PressMouse(MouseButton button)
    {
        state.Input.PressMouse(button);
        mouseDown(new(button));
    }

    /// <summary>Injects a mouse button release into the next exact agent-controlled frame.</summary>
    internal void ReleaseMouse(MouseButton button)
    {
        state.Input.ReleaseMouse(button);
        mouseUp(new(button));
    }

    /// <summary>Injects an absolute cursor move in simulated window coordinates.</summary>
    internal void MoveMouse(Vec2 position)
    {
        state.MousePosition = position;
        mouseMove(new(position));
    }

    /// <summary>Injects a relative cursor move in simulated window coordinates.</summary>
    internal void PanMouse(Vec2 delta) => MoveMouse(state.MousePosition + delta);

    /// <summary>Injects a mouse wheel offset into the next exact agent-controlled frame.</summary>
    internal void ScrollMouse(Vec2 offset) => mouseWheel(new(offset));

    /// <summary>Injects one Unicode scalar of text input.</summary>
    internal void EnterText(Rune rune)
    {
        state.Input.AddText(rune);
        textInput(new(rune));
    }

    /// <summary>Injects all Unicode scalar values from a string as text input.</summary>
    internal void EnterText(string text)
    {
        foreach (var rune in text.EnumerateRunes())
            EnterText(rune);
    }

    /// <summary>Changes focus state observed by the window loop.</summary>
    internal void SetFocus(bool isFocused)
    {
        state.IsFocused = isFocused;
        focusChanged(isFocused);
    }

    /// <summary>Injects a synthetic OS file-drop event with one or more paths.</summary>
    internal void DropFiles(IReadOnlyList<string> paths)
    {
        if (paths.Count > 0)
            filesDropped(new(paths));
    }

    /// <summary>Connects a synthetic gamepad slot.</summary>
    internal void ConnectGamepad(int slot, string name, GamepadGlyphStyle style)
    {
        state.Input.ConnectGamepad(slot, name, style);
        gamepadConnectionChanged(slot, true);
    }

    /// <summary>Disconnects a synthetic gamepad slot.</summary>
    internal void DisconnectGamepad(int slot)
    {
        state.Input.DisconnectGamepad(slot);
        gamepadConnectionChanged(slot, false);
    }

    /// <summary>Presses a synthetic gamepad button.</summary>
    internal void PressGamepadButton(int slot, GamepadButtons button) => state.Input.SetGamepadButton(slot, button, true);

    /// <summary>Releases a synthetic gamepad button.</summary>
    internal void ReleaseGamepadButton(int slot, GamepadButtons button) => state.Input.SetGamepadButton(slot, button, false);

    /// <summary>Sets a synthetic gamepad axis value.</summary>
    internal void SetGamepadAxis(int slot, GamepadAxis axis, float value) => state.Input.SetGamepadAxis(slot, axis, value);

    /// <summary>Injects a window resize event and updates the simulated drawable size.</summary>
    internal void ResizeWindow(Vec2u size)
    {
        setClientSize(size);
        resize(new(state.ClientSize));
    }

    /// <summary>Injects a simulated top-level window move event.</summary>
    internal void MoveWindow(Vec2i position) => move(new(position));

    /// <summary>Invokes exactly one logical update with the supplied delta.</summary>
    internal void Update(double deltaSeconds)
    {
        if (state.TryUpdate(deltaSeconds))
        {
            updateFrame(new(deltaSeconds, state.Time));
            afterUpdate?.Invoke(deltaSeconds);
        }

        state.Input.ClearPendingText();
    }

    /// <summary>Pans the mouse, then invokes exactly one logical update with the supplied delta.</summary>
    internal void Update(double deltaSeconds, Vec2 mouseDelta)
    {
        PanMouse(mouseDelta);
        Update(deltaSeconds);
    }

    /// <summary>Invokes exactly one render frame without advancing host time.</summary>
    internal void Render(double deltaSeconds = 0)
    {
        if (state.TryRender(deltaSeconds))
            renderFrame(new(deltaSeconds, state.Time));
    }

    /// <summary>Invokes exactly one update and one render using the same explicit delta.</summary>
    internal void Step(double deltaSeconds)
    {
        Update(deltaSeconds);
        Render(deltaSeconds);
    }

    /// <summary>Invokes a fixed number of updates with the same explicit delta.</summary>
    internal void Advance(int count, double deltaSeconds)
    {
        AgentWindowState.ValidateCount(count);
        for (var i = 0; i < count && !state.IsExiting; i++)
            Update(deltaSeconds);
    }

    /// <summary>Invokes fixed updates while applying the same cursor delta before each update.</summary>
    internal void Advance(int count, double deltaSeconds, Vec2 mouseDeltaPerUpdate)
    {
        AgentWindowState.ValidateCount(count);
        for (var i = 0; i < count && !state.IsExiting; i++)
            Update(deltaSeconds, mouseDeltaPerUpdate);
    }

    /// <summary>Gets tracked input state for diagnostics.</summary>
    internal AgentWindowInputState Input => state.Input;

    /// <summary>Gets the last synthetic pointer position even when the wrapped host is in ordinary native mode.</summary>
    internal Vec2 MousePosition => state.MousePosition;

    /// <summary>Gets the synthetic focus value used by input-state diagnostics.</summary>
    internal bool IsFocused => state.IsFocused;
}
