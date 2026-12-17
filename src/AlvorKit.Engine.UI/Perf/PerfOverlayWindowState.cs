using System.Globalization;

namespace AlvorKit;

/// <summary>
/// Shared root display-settings controller managing monitor polling, window/VSync/FPS presets, and inline exact-FPS
/// editing for both <see cref="PerfOverlayWindowControls"/> and game display settings menus.
/// </summary>
[Root]
public class PerfOverlayWindowState(
    RootScreen screen,
    RootKeyboard keyboard,
    RootUi ui,
    RootPerf perf,
    RootText text)
{
    private const int MaxFpsCap = 1000;
    private const int MaxFpsDigits = 4;
    private static readonly long MonitorRefreshTicks = Stopwatch.Frequency;

    private readonly List<MonitorInfo> monitors = [];
    private EditState edit;

    /// <summary>Gets whether an inline FPS cap input box is currently capturing keyboard digits.</summary>
    public bool IsEditing => edit.Target != EditTarget.None;

    /// <summary>Gets whether the foreground FPS cap input box is currently being edited.</summary>
    public bool IsEditingForeground => edit.Target == EditTarget.Foreground;

    /// <summary>Gets whether the background FPS cap input box is currently being edited.</summary>
    public bool IsEditingBackground => edit.Target == EditTarget.Background;

    /// <summary>Processes inline exact-FPS text editing and keeps <see cref="RootPerf.IsCapturingInput"/> synchronized.</summary>
    public void Update()
    {
        edit.EscapeConsumed = false;

        if (edit.Target != EditTarget.None && edit.FromOverlay && perf.Mode != PerfOverlayMode.Compact)
        {
            CancelEdit();
            return;
        }

        if (edit.Target == EditTarget.None)
        {
            perf.IsCapturingInput = false;
            return;
        }

        perf.IsCapturingInput = true;

        if (keyboard.IsKeyPressed(Keys.Escape))
        {
            CancelEdit();
            edit.EscapeConsumed = true;
            return;
        }

        if (keyboard.IsKeyPressed(Keys.Enter) || keyboard.IsKeyPressed(Keys.KeypadEnter))
        {
            CommitEdit();
            return;
        }

        if (keyboard.IsKeyPressedRepeated(Keys.Backspace) && edit.Buffer.Length > 0)
            edit.Buffer = edit.Buffer[..^1];

        var typed = keyboard.Text;

        for (var i = 0; i < typed.Count; i++)
        {
            var value = typed[i].Value;

            if (value is >= '0' and <= '9' && edit.Buffer.Length < MaxFpsDigits)
                edit.Buffer += (char)value;
        }
    }

    /// <summary>Enters inline numeric editing from the performance overlay for foreground or background FPS.</summary>
    public void BeginEdit(bool foreground, int current) => BeginEditInternal(foreground, current, true);

    /// <summary>Enters inline numeric editing from a settings menu without cancelling when the perf overlay is hidden.</summary>
    public void BeginMenuEdit(bool foreground, int current) => BeginEditInternal(foreground, current, false);

    /// <summary>Returns whether Escape was consumed by cancelling an inline edit during the current tick.</summary>
    public bool ConsumeEscape()
    {
        var consumed = edit.EscapeConsumed;
        edit.EscapeConsumed = false;
        return consumed;
    }

    /// <summary>Cancels any active inline FPS cap edit without modifying the current limit.</summary>
    public void CancelEdit()
    {
        edit.Target = EditTarget.None;
        edit.FromOverlay = false;
        edit.Buffer = string.Empty;
        perf.IsCapturingInput = false;
    }

    /// <summary>Switches to a normal resizable window and cancels any active FPS edit.</summary>
    public void SetWindowed() => ApplyDisplayAction(screen.Restore);

    /// <summary>Maximizes the window and cancels any active FPS edit.</summary>
    public void SetMaximized() => ApplyDisplayAction(screen.Maximize);

    /// <summary>Enters borderless fullscreen and cancels any active FPS edit.</summary>
    public void SetBorderless() => ApplyDisplayAction(() => screen.IsFullscreen = true);

    /// <summary>Applies a presentation sync mode and cancels any active FPS edit.</summary>
    public void SetVSync(VSyncMode mode) => ApplyDisplayAction(() => screen.VSyncMode = mode);

    /// <summary>Applies a foreground FPS cap and cancels any active FPS edit.</summary>
    public void SetMaxFps(int fps) => ApplyDisplayAction(() => screen.MaxFps = fps);

    /// <summary>Applies an unfocused background FPS cap and cancels any active FPS edit.</summary>
    public void SetBackgroundMaxFps(int fps) => ApplyDisplayAction(() => screen.BackgroundMaxFps = fps);

    /// <summary>Restores safe universal display defaults and cancels any active FPS edit.</summary>
    public void ApplyDefaults() => ApplyDisplayAction(screen.ApplyOptimalDefaults);

    /// <summary>Steps the foreground or background FPS cap by 1 (or 10 while Shift is held).</summary>
    public void StepCap(bool foreground, int dir)
    {
        CancelEdit();
        var shift = keyboard.IsKeyDown(Keys.LeftShift) || keyboard.IsKeyDown(Keys.RightShift);
        var step = dir * (shift ? 10 : 1);

        if (foreground)
            screen.MaxFps = WindowScreen.StepFpsCap(screen.MaxFps, step, WindowScreen.MinMaxFps, MaxFpsCap);
        else screen.BackgroundMaxFps = WindowScreen.StepFpsCap(
            screen.BackgroundMaxFps, step, WindowScreen.MinBackgroundMaxFps, MaxFpsCap);
    }

    /// <summary>Increments or decrements an FPS cap through caller-supplied accessors.</summary>
    public void StepCap(bool foreground, Func<int> get, Action<int> set, int dir)
    {
        CancelEdit();
        var shift = keyboard.IsKeyDown(Keys.LeftShift) || keyboard.IsKeyDown(Keys.RightShift);
        var min = foreground ? WindowScreen.MinMaxFps : WindowScreen.MinBackgroundMaxFps;
        set(WindowScreen.StepFpsCap(get(), dir * (shift ? 10 : 1), min, MaxFpsCap));
    }

    /// <summary>Formats either the live edit buffer with caret or the current screen FPS limit.</summary>
    public ReadOnlySpan<char> FormatEditOrValue(bool foreground)
    {
        var current = foreground ? screen.MaxFps : screen.BackgroundMaxFps;
        return FormatEditOrValue(foreground, current, foreground ? "Uncap" : "Match");
    }

    /// <summary>Formats either the live edit buffer with caret or the supplied numeric FPS limit.</summary>
    public ReadOnlySpan<char> FormatEditOrValue(bool foreground, int current, string zeroLabel)
    {
        var active = foreground ? edit.Target == EditTarget.Foreground : edit.Target == EditTarget.Background;

        if (active)
            return text.Format("{0}_", edit.Buffer);

        return current <= 0 ? zeroLabel : text.Format("{0}", current);
    }

    /// <summary>Refreshes the cached display list immediately when <paramref name="force"/> is true, or once per second otherwise.</summary>
    public void RefreshMonitors(bool force)
    {
        var now = Stopwatch.GetTimestamp();

        if (!force && edit.LastMonitorPoll != 0 && now - edit.LastMonitorPoll < MonitorRefreshTicks)
            return;

        edit.LastMonitorPoll = now;
        screen.GetMonitors(monitors);
    }

    /// <summary>Moves the window to the next connected monitor when more than one display is present.</summary>
    public void CycleMonitor()
    {
        CancelEdit();
        RefreshMonitors(true);

        if (monitors.Count > 1)
            screen.MonitorIndex = (Math.Clamp(screen.MonitorIndex, 0, monitors.Count - 1) + 1) % monitors.Count;
    }

    /// <summary>Returns the active monitor's refresh rate clamped into the valid FPS cap range.</summary>
    public int ResolveRefreshPreset()
    {
        var hz = ActiveMonitorRefreshRate();
        return hz >= WindowScreen.MinMaxFps ? Math.Min(hz, MaxFpsCap) : 60;
    }

    /// <summary>Returns whether the active monitor refresh rate differs from the standard 60/120/144/240 preset buttons.</summary>
    public bool HasDistinctRefreshPreset() => ResolveRefreshPreset() is not (60 or 120 or 144 or 240);

    /// <summary>Formats the active display refresh preset label.</summary>
    public ReadOnlySpan<char> FormatRefreshLabel() => text.Format("{0}Hz", ResolveRefreshPreset());

    /// <summary>Computes the adaptive high-refresh VRR preset (<c>Refresh - 3</c> on 90 Hz+ displays, otherwise 360).</summary>
    public int ResolveSpecialFpsPreset()
    {
        var hz = ActiveMonitorRefreshRate();
        return hz >= 90 ? Math.Max(60, hz - 3) : 360;
    }

    /// <summary>Computes the adaptive VRR preset along with whether it derives from the active display refresh rate.</summary>
    public (int Fps, bool IsVrr) ResolveVrrPreset()
    {
        var hz = ActiveMonitorRefreshRate();
        return hz >= 90 ? (Math.Max(60, hz - 3), true) : (360, false);
    }

    /// <summary>Formats the label for the adaptive high-refresh FPS preset button.</summary>
    public ReadOnlySpan<char> FormatSpecialFpsLabel()
    {
        var (fps, isVrr) = ResolveVrrPreset();
        return isVrr ? text.Format("{0}*", fps) : text.Format("{0}", fps);
    }

    /// <summary>Formats the compact active monitor label for the performance overlay.</summary>
    public ReadOnlySpan<char> FormatMonitorLabel()
    {
        RefreshMonitors(false);
        return PerfOverlayDisplayText.FormatCompactMonitor(text, monitors, screen.MonitorIndex);
    }

    /// <summary>Formats a detailed active monitor label including resolution and refresh rate for settings menus.</summary>
    public ReadOnlySpan<char> FormatMonitorDetailedLabel()
    {
        RefreshMonitors(false);
        return PerfOverlayDisplayText.FormatDetailedMonitor(text, monitors, screen.MonitorIndex);
    }

    private void ApplyDisplayAction(Action action)
    {
        CancelEdit();
        action();
    }

    private void BeginEditInternal(bool foreground, int current, bool fromOverlay)
    {
        ui.Focus.Focus(default, false);
        edit.Target = foreground ? EditTarget.Foreground : EditTarget.Background;
        edit.FromOverlay = fromOverlay;
        edit.Buffer = current > 0 ? current.ToString(CultureInfo.InvariantCulture) : string.Empty;
        perf.IsCapturingInput = true;
    }

    private int ActiveMonitorRefreshRate()
    {
        RefreshMonitors(false);

        if (monitors.Count == 0)
            return 0;

        return monitors[Math.Clamp(screen.MonitorIndex, 0, monitors.Count - 1)].RefreshRate;
    }

    private void CommitEdit()
    {
        var min = edit.Target == EditTarget.Foreground ? WindowScreen.MinMaxFps : WindowScreen.MinBackgroundMaxFps;
        var value = int.TryParse(edit.Buffer, NumberStyles.None, CultureInfo.InvariantCulture, out var parsed)
            ? WindowScreen.NormalizeFpsCap(Math.Clamp(parsed, 0, MaxFpsCap), min)
            : 0;

        if (edit.Target == EditTarget.Foreground)
            screen.MaxFps = value;
        else if (edit.Target == EditTarget.Background)
            screen.BackgroundMaxFps = value;

        CancelEdit();
    }

    private enum EditTarget { None, Foreground, Background }

    private struct EditState
    {
        public EditTarget Target;
        public string Buffer;
        public long LastMonitorPoll;
        public bool FromOverlay;
        public bool EscapeConsumed;
    }
}
