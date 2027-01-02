namespace AlvorKit;

/// <summary>Deterministic post-mount interaction driver used by <see cref="IMenuStory.Play"/> and <c>POST /api/interact</c>.</summary>
/// <param name="ui">Live UI runtime hosting the mounted story.</param>
/// <param name="storySurface">Story surface audited and inspected by this driver.</param>
/// <param name="inputBridge">Input and frame-stepping bridge (GPU window host or headless test harness).</param>
/// <param name="storyId">Identifier of the active story.</param>
/// <param name="onInteraction">Optional callback emitting structured interaction events to the daemon SSE stream.</param>
/// <param name="expectNoScrollOverflow">Whether scrollable containers in this story must fit without scrolling.</param>
public class WorkbenchDriver(
    UiRuntime ui,
    UiSurface storySurface,
    IWorkbenchInputBridge inputBridge,
    string storyId,
    Action<WorkbenchInteractResult>? onInteraction,
    bool expectNoScrollOverflow)
{
    /// <summary>Default fixed timestep in seconds used by <see cref="StepFrames(int)"/>.</summary>
    public const double DefaultDeltaSeconds = 1.0 / 60.0;

    /// <summary>Creates a driver without an interaction telemetry callback.</summary>
    public WorkbenchDriver(UiRuntime ui, UiSurface storySurface, IWorkbenchInputBridge inputBridge, string storyId)
        : this(ui, storySurface, inputBridge, storyId, null, false) { }

    /// <summary>Creates a driver with an interaction telemetry callback and default scroll auditing.</summary>
    public WorkbenchDriver(
        UiRuntime ui,
        UiSurface storySurface,
        IWorkbenchInputBridge inputBridge,
        string storyId,
        Action<WorkbenchInteractResult>? onInteraction)
        : this(ui, storySurface, inputBridge, storyId, onInteraction, false) { }

    /// <summary>Captures the live UI hierarchy across surfaces for locator queries.</summary>
    public BridgeUiCapture CaptureUi() => WorkbenchUiCapture.Capture(ui, storySurface);

    /// <summary>Runs <see cref="BridgeEngineUiAuditor.AuditSurface(UiRuntime, UiSurface, string, bool)"/> on the active story surface.</summary>
    public BridgeUiAuditReport Audit() =>
        BridgeEngineUiAuditor.AuditSurface(ui, storySurface, storyId, expectNoScrollOverflow);

    /// <summary>Locates the first visible control matching <paramref name="text"/> (case-insensitive substring) and clicks it.</summary>
    public WorkbenchInteractResult ClickText(string text) => ClickText(text, false, 0);

    /// <summary>Locates the <paramref name="index"/>-th visible control matching <paramref name="text"/> and clicks it.</summary>
    public WorkbenchInteractResult ClickText(string text, bool exact, int index)
    {
        var capture = CaptureUi();

        if (!BridgeUiLocator.TryFindByText(capture, text, exact, index, out var target))
        {
            var msg = $"WorkbenchDriver could not locate visible UI text '{text}' (exact={exact}, index={index}).";
            throw new InvalidOperationException(msg);
        }

        inputBridge.ClickPointer(target.ScreenCenter);
        inputBridge.StepFrame(DefaultDeltaSeconds);
        return Emit("click-text", text, target);
    }

    /// <summary>Locates the first visible control matching <paramref name="text"/> (case-insensitive substring) and hovers it.</summary>
    public WorkbenchInteractResult HoverText(string text) => HoverText(text, false, 0);

    /// <summary>Locates the <paramref name="index"/>-th visible control matching <paramref name="text"/> and hovers it.</summary>
    public WorkbenchInteractResult HoverText(string text, bool exact, int index)
    {
        var capture = CaptureUi();

        if (!BridgeUiLocator.TryFindByText(capture, text, exact, index, out var target))
        {
            var msg = $"WorkbenchDriver could not locate visible UI text '{text}' (exact={exact}, index={index}).";
            throw new InvalidOperationException(msg);
        }

        inputBridge.HoverPointer(target.ScreenCenter);
        inputBridge.StepFrame(DefaultDeltaSeconds);
        return Emit("hover-text", text, target);
    }

    /// <summary>Locates a visible control by its exact semantic <paramref name="uiKey"/> and clicks it.</summary>
    public WorkbenchInteractResult ClickId(string uiKey)
    {
        var capture = CaptureUi();

        if (!BridgeUiLocator.TryFindByKey(capture, uiKey, out var target))
            throw new InvalidOperationException($"WorkbenchDriver could not locate visible UI key '{uiKey}'.");

        inputBridge.ClickPointer(target.ScreenCenter);
        inputBridge.StepFrame(DefaultDeltaSeconds);
        return Emit("click-id", uiKey, target);
    }

    /// <summary>Locates a visible control by its exact semantic <paramref name="uiKey"/> and hovers its center.</summary>
    public WorkbenchInteractResult HoverId(string uiKey) => HoverIdAt(uiKey, 0.5f, 0.5f);

    /// <summary>Locates a visible control by <paramref name="uiKey"/> and hovers a normalized point within its bounds.</summary>
    public WorkbenchInteractResult HoverIdAt(string uiKey, float normX, float normY)
    {
        var capture = CaptureUi();

        if (!BridgeUiLocator.TryFindByKey(capture, uiKey, out var target))
            throw new InvalidOperationException($"WorkbenchDriver could not locate visible UI key '{uiKey}'.");

        var rect = target.Node.ScreenRect;
        var pos = new Vec2(
            rect.Min.X + rect.Size.X * Math.Clamp(normX, 0f, 1f),
            rect.Min.Y + rect.Size.Y * Math.Clamp(normY, 0f, 1f));
        inputBridge.HoverPointer(pos);
        inputBridge.StepFrame(DefaultDeltaSeconds);
        return EmitAt("hover-id", uiKey, target, pos);
    }

    /// <summary>Presses and releases <paramref name="key"/> and steps one frame.</summary>
    public WorkbenchInteractResult PressKey(Keys key)
    {
        inputBridge.PressKey(key);
        inputBridge.StepFrame(DefaultDeltaSeconds);

        var result = new WorkbenchInteractResult(
            true, "press-key", key.ToString(), null, null, 0f, 0f, DateTimeOffset.UtcNow, null);
        onInteraction?.Invoke(result);
        return result;
    }

    /// <summary>Advances the UI runtime by <paramref name="count"/> frames at 60 Hz.</summary>
    public void StepFrames(int count) => StepFrames(count, DefaultDeltaSeconds);

    /// <summary>Advances the UI runtime by <paramref name="count"/> frames using <paramref name="dt"/> seconds per frame.</summary>
    public void StepFrames(int count, double dt)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);

        for (var i = 0; i < count; i++)
            inputBridge.StepFrame(dt);
    }

    private WorkbenchInteractResult Emit(string action, string query, BridgeUiLocatedNode target) =>
        EmitAt(action, query, target, target.ScreenCenter);

    private WorkbenchInteractResult EmitAt(string action, string query, BridgeUiLocatedNode target, Vec2 pos)
    {
        var result = new WorkbenchInteractResult(
            true, action, query, target.NodePath, target.Node.UiKey, pos.X, pos.Y, DateTimeOffset.UtcNow, null);
        onInteraction?.Invoke(result);
        return result;
    }
}
