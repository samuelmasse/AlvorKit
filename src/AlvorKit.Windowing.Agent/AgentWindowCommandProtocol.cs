namespace AlvorKit;

/// <summary>Applies parsed agent commands to the agent-controlled window host.</summary>
internal class AgentWindowCommandProtocol(
    AgentGlfwWindowHost host,
    TextWriter output,
    Action<string>? screenshot,
    AgentWindowRecorder? recorder)
{
    private string? executionError;

    internal bool ContinueReading { get; private set; } = true;

    internal void Reset()
    {
        ContinueReading = true;
        executionError = null;
    }

    internal void ThrowIfFailed()
    {
        if (executionError is not null)
            throw new InvalidOperationException(executionError);
    }

    internal void Update(double delta, Vec2 mouseDelta) => host.Agent.Update(delta, mouseDelta);

    internal void Advance(int count, double delta, Vec2 mouseDelta) => host.Agent.Advance(count, delta, mouseDelta);

    internal void Click(Vec2 position, double delta) => AgentWindowGestureDriver.Click(host.Agent, position, delta);

    internal void Drag(Vec2 start, Vec2 end, int steps, double delta) => AgentWindowGestureDriver.Drag(host.Agent, start, end, steps, delta);

    internal void Render(double delta) => host.Agent.Render(delta);

    internal void Step(double delta) => host.Agent.Step(delta);

    internal void Key(Keys key, AgentWindowKeyCommandAction action)
    {
        switch (action)
        {
            case AgentWindowKeyCommandAction.Down:
                host.Agent.PressKey(key);
                break;
            case AgentWindowKeyCommandAction.Up:
                host.Agent.ReleaseKey(key);
                break;
            case AgentWindowKeyCommandAction.Repeat:
                host.Agent.RepeatKey(key);
                break;
        }
    }

    internal void Mouse(MouseButton button, AgentWindowMouseCommandAction action)
    {
        if (action == AgentWindowMouseCommandAction.Down)
            host.Agent.PressMouse(button);
        else host.Agent.ReleaseMouse(button);
    }

    internal void ConnectGamepad(int slot, GamepadGlyphStyle style, string[]? nameWords) =>
        host.Agent.ConnectGamepad(slot, JoinedWords(nameWords), style);

    internal void DisconnectGamepad(int slot) => host.Agent.DisconnectGamepad(slot);

    internal void GamepadButton(int slot, GamepadButtons button, AgentWindowMouseCommandAction action)
    {
        if (action == AgentWindowMouseCommandAction.Down)
            host.Agent.PressGamepadButton(slot, button);
        else host.Agent.ReleaseGamepadButton(slot, button);
    }

    internal void GamepadAxis(int slot, GamepadAxis axis, float value) => host.Agent.SetGamepadAxis(slot, axis, value);

    internal void MoveMouse(Vec2 position) => host.Agent.MoveMouse(position);

    internal void PanMouse(Vec2 delta) => host.Agent.PanMouse(delta);

    internal void ScrollMouse(Vec2 delta) => host.Agent.ScrollMouse(delta);

    internal void ResizeWindow(Vec2u size) => host.Agent.ResizeWindow(size);

    internal void Text(string[]? words) => host.Agent.EnterText(JoinedWords(words));

    internal void Clipboard(string[]? words) => host.Clipboard = JoinedWords(words);

    internal void Drop(string[]? words)
    {
        var path = JoinedWords(words);

        if (path.Length > 0)
            host.Agent.DropFiles([path]);
    }

    internal void Screenshot(string path)
    {
        if (screenshot == null)
        {
            executionError = "This agent window host does not support screenshots.";
            return;
        }

        screenshot(path);
    }

    internal void RecordStart(AgentRecordStartOptions options)
    {
        if (recorder == null)
        {
            executionError = "This agent window host does not support video recording.";
            return;
        }

        output.WriteLine(recorder.Start(options));
    }

    internal void RecordMark(string kind, string label, string? data)
    {
        if (recorder == null)
        {
            executionError = "This agent window host does not support video recording.";
            return;
        }

        output.WriteLine(recorder.Mark(kind, label, data));
    }

    internal void RecordStop()
    {
        if (recorder == null)
        {
            executionError = "This agent window host does not support video recording.";
            return;
        }

        output.WriteLine(recorder.Stop());
    }

    internal void SetFocus(bool value) => host.Agent.SetFocus(value);

    internal void SetVisible(bool value) => host.IsVisible = value;

    internal void Close() => host.Close();

    internal void StopReading() => ContinueReading = false;

    /// <summary>Writes deterministic time, frame counts, synthetic pointer position, and cursor mode.</summary>
    internal void WriteState()
    {
        var mouse = host.Agent.MousePosition;
        output.WriteLine(string.Format(
            CultureInfo.InvariantCulture,
            "time={0:0.########} updates={1} renders={2} mouse=<{3:0.###} {4:0.###}> cursor={5}",
            host.Time,
            host.UpdateCount,
            host.RenderCount,
            mouse.X,
            mouse.Y,
            host.CursorMode));
    }

    /// <summary>Writes synthetic focus, pointer, held input, and pending text state.</summary>
    internal void WriteInputState() => AgentWindowInputStateWriter.Write(
        output,
        host.Agent.IsFocused,
        host.Agent.MousePosition,
        host.Agent.Input);

    internal bool TryOptionalVector(float? x, float? y, out Vec2 value)
    {
        if (!x.HasValue && !y.HasValue)
        {
            value = default;
            return true;
        }

        if (!x.HasValue || !y.HasValue)
        {
            executionError = "Expected zero or two vector components.";
            value = default;
            return false;
        }

        value = new(x.Value, y.Value);
        return true;
    }

    private static string JoinedWords(string[]? words) =>
        words is null || words.Length == 0 ? string.Empty : string.Join(' ', words);
}
