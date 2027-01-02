namespace AlvorKit;

/// <summary>Applies parsed agent commands to the agent-controlled window host.</summary>
internal class AgentWindowCommandProtocol(
    AgentGlfwWindowHost host,
    TextWriter output,
    Action<string>? screenshot,
    AgentWindowRecorder? recorder)
{
    private string? executionError;
    private bool continueReading = true;

    internal bool ContinueReading => continueReading;

    internal void Reset()
    {
        continueReading = true;
        executionError = null;
    }

    internal void ThrowIfFailed()
    {
        if (executionError != null)
            throw new InvalidOperationException(executionError);
    }

    internal void Update(double delta, Vec2 mouseDelta) => host.Agent.Update(delta, mouseDelta);

    internal void Advance(int count, double delta, Vec2 mouseDelta)
    {
        host.Agent.Advance(count, delta, mouseDelta);
        var pos = host.Agent.MousePosition;
        EmitLiveEvent(
            "updates",
            string.Format(CultureInfo.InvariantCulture, "updates {0} {1:0.####}", count, delta),
            null,
            null,
            pos.X,
            pos.Y,
            null);
    }

    internal void Click(Vec2 position, double delta)
    {
        host.ClickPointer(position, delta);
        EmitLiveEvent("click", "click", null, null, position.X, position.Y, null);
    }

    internal void Drag(Vec2 start, Vec2 end, int steps, double delta)
    {
        host.DragPointer(start, end, steps, delta);
        EmitLiveEvent("drag", "drag", null, null, end.X, end.Y, null);
    }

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
        {
            host.Agent.PressMouse(button);
            var pos = host.Agent.MousePosition;
            EmitLiveEvent("mouse-down", AgentWindowInputStateWriter.MouseButtonName(button), null, null, pos.X, pos.Y, null);
        }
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

    internal void MoveMouse(Vec2 position)
    {
        host.Agent.MoveMouse(position);
        EmitLiveEvent("move", "move", null, null, position.X, position.Y, null);
    }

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
        var label = string.IsNullOrWhiteSpace(path) ? "screenshot" : Path.GetFileName(path);
        var resolvedPath = string.IsNullOrWhiteSpace(path) ? null : Path.GetFullPath(path);
        EmitLiveEvent("screenshot", label, null, null, null, null, resolvedPath);
    }

    internal void UiTree(bool visibleOnly)
    {
        if (!TryGetUiLocator(out var locator))
            return;

        var tree = locator.FormatTree(visibleOnly);

        if (!string.IsNullOrEmpty(tree))
            output.WriteLine(tree.TrimEnd('\r', '\n'));

        var label = visibleOnly ? "ui-tree --visible-only" : "ui-tree";
        EmitLiveEvent("ui-tree", label, null, null, null, null, null);
    }

    internal void ClickText(string[]? words, bool exact, int index)
    {
        if (!TryLocateByText(words, exact, index, out var query, out var target))
            return;

        host.ClickPointer(target.Center, AgentWindowGestureDriver.DefaultDelta);
        EmitLiveEvent("click-text", target.Label, query, target.UiKey, target.Center.X, target.Center.Y, null);
        WriteUiTarget("click-text", target);
    }

    internal void HoverText(string[]? words, bool exact, int index)
    {
        if (!TryLocateByText(words, exact, index, out var query, out var target))
            return;

        host.HoverPointer(target.Center, AgentWindowGestureDriver.DefaultDelta);
        EmitLiveEvent("hover-text", target.Label, query, target.UiKey, target.Center.X, target.Center.Y, null);
        WriteUiTarget("hover-text", target);
    }

    internal void ClickId(string key)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            executionError = "UI key must not be empty.";
            return;
        }

        if (!TryGetUiLocator(out var locator))
            return;

        if (!locator.TryLocateByKey(key, out var target))
        {
            executionError = $"No UI target matched key \"{key}\".";
            return;
        }

        host.ClickPointer(target.Center, AgentWindowGestureDriver.DefaultDelta);
        EmitLiveEvent("click-id", target.Label, null, target.UiKey ?? key, target.Center.X, target.Center.Y, null);
        WriteUiTarget("click-id", target);
    }

    internal void UiAudit(bool failOnError)
    {
        if (!TryGetUiLocator(out var locator))
            return;

        var summary = locator.RunAudit();
        var counts = string.Format(
            CultureInfo.InvariantCulture,
            "nodes={0} errors={1} warnings={2}",
            summary.NodeCount,
            summary.ErrorCount,
            summary.WarningCount);

        if (!string.IsNullOrWhiteSpace(summary.CompactReport))
            output.WriteLine(summary.CompactReport.TrimEnd('\r', '\n'));
        else output.WriteLine("ui-audit " + counts);

        EmitLiveEvent("ui-audit", counts, null, null, null, null, null);

        if (failOnError && summary.ErrorCount > 0)
        {
            executionError = string.Format(
                CultureInfo.InvariantCulture,
                "UI audit failed with {0} error(s) and {1} warning(s) across {2} node(s).",
                summary.ErrorCount,
                summary.WarningCount,
                summary.NodeCount);
        }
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

    internal void StopReading() => continueReading = false;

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

    private bool TryGetUiLocator(out IAgentUiLocator locator)
    {
        var registered = host.UiLocator;

        if (registered == null)
        {
            executionError = "No UI locator is registered on this agent window host.";
            locator = null!;
            return false;
        }

        locator = registered;
        return true;
    }

    private bool TryLocateByText(
        string[]? words,
        bool exact,
        int index,
        out string query,
        out AgentUiTarget target)
    {
        query = JoinedWords(words);
        target = default;

        if (string.IsNullOrWhiteSpace(query))
        {
            executionError = "UI text query must not be empty.";
            return false;
        }

        if (index < 0)
        {
            executionError = "UI match index must be non-negative.";
            return false;
        }

        if (!TryGetUiLocator(out var locator))
            return false;

        if (!locator.TryLocateByText(query, exact, index, out target))
        {
            executionError = $"No UI target matched text \"{query}\" (exact={exact}, index={index}).";
            return false;
        }

        return true;
    }

    private void WriteUiTarget(string commandName, AgentUiTarget target) =>
        output.WriteLine(string.Format(
            CultureInfo.InvariantCulture,
            "{0} label=\"{1}\" key={2} kind={3} center=<{4:0.###} {5:0.###}>",
            commandName,
            target.Label,
            target.UiKey ?? "-",
            target.Kind,
            target.Center.X,
            target.Center.Y));

    private void EmitLiveEvent(
        string kind,
        string label,
        string? query,
        string? uiKey,
        float? x,
        float? y,
        string? path) =>
        host.PublishLiveEvent(new(kind, label, query, uiKey, x, y, path, DateTimeOffset.UtcNow));

    private static string JoinedWords(string[]? words) =>
        words == null || words.Length == 0 ? string.Empty : string.Join(' ', words);
}
