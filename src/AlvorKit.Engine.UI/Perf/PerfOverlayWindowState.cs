using System.Globalization;

namespace AlvorKit;

/// <summary>Manages monitor polling, FPS preset resolution, and inline exact-FPS editing state for <see cref="PerfOverlayWindowControls"/>.</summary>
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
    private EditTarget editTarget;
    private string editBuffer = string.Empty;
    private long lastMonitorPoll;

    /// <summary>Gets whether the overlay is currently capturing typed digits for an exact FPS cap.</summary>
    public bool IsEditing => editTarget != EditTarget.None;

    /// <summary>Gets whether the foreground FPS cap input box is currently being edited.</summary>
    public bool IsEditingForeground => editTarget == EditTarget.Foreground;

    /// <summary>Gets whether the background FPS cap input box is currently being edited.</summary>
    public bool IsEditingBackground => editTarget == EditTarget.Background;

    /// <summary>Processes inline exact-FPS text editing and keeps <see cref="RootPerf.IsCapturingInput"/> synchronized.</summary>
    public void Update()
    {
        if (editTarget != EditTarget.None && perf.Mode != PerfOverlayMode.Compact)
        {
            CancelEdit();
            perf.IsCapturingInput = false;
            return;
        }

        if (editTarget == EditTarget.None)
        {
            perf.IsCapturingInput = false;
            return;
        }

        perf.IsCapturingInput = true;

        if (keyboard.IsKeyPressed(Keys.Escape))
        {
            CancelEdit();
            return;
        }

        if (keyboard.IsKeyPressed(Keys.Enter))
        {
            CommitEdit();
            return;
        }

        if (keyboard.IsKeyPressedRepeated(Keys.Backspace) && editBuffer.Length > 0)
            editBuffer = editBuffer[..^1];

        foreach (var rune in keyboard.Text)
        {
            if (rune.Value is >= '0' and <= '9' && editBuffer.Length < MaxFpsDigits)
                editBuffer += (char)rune.Value;
        }
    }

    /// <summary>Enters inline numeric editing for the foreground (<paramref name="foreground"/> true) or background FPS cap.</summary>
    public void BeginEdit(bool foreground, int current)
    {
        ui.Focus.Focus(default, false);
        editTarget = foreground ? EditTarget.Foreground : EditTarget.Background;
        editBuffer = current > 0 ? current.ToString(CultureInfo.InvariantCulture) : string.Empty;
        perf.IsCapturingInput = true;
    }

    /// <summary>Cancels any active inline FPS cap edit without modifying the current limit.</summary>
    public void CancelEdit()
    {
        editTarget = EditTarget.None;
        editBuffer = string.Empty;
    }

    /// <summary>Increments or decrements an FPS cap by 1 (or 10 while Shift is held), stepping cleanly across the minimum positive floor.</summary>
    public void StepCap(bool foreground, Func<int> get, Action<int> set, int dir)
    {
        CancelEdit();
        var shift = keyboard.IsKeyDown(Keys.LeftShift) || keyboard.IsKeyDown(Keys.RightShift);
        var min = foreground ? WindowScreen.MinMaxFps : WindowScreen.MinBackgroundMaxFps;
        set(WindowScreen.StepFpsCap(get(), dir * (shift ? 10 : 1), min, MaxFpsCap));
    }

    /// <summary>Formats either the live edit buffer with caret or the current numeric FPS limit.</summary>
    public ReadOnlySpan<char> FormatEditOrValue(bool foreground, int current, string zeroLabel)
    {
        var active = foreground ? editTarget == EditTarget.Foreground : editTarget == EditTarget.Background;

        if (active)
            return text.Format("{0}_", editBuffer);

        return current <= 0 ? zeroLabel : text.Format("{0}", current);
    }

    /// <summary>Refreshes the cached display list immediately when <paramref name="force"/> is true, or once per second otherwise.</summary>
    public void RefreshMonitors(bool force)
    {
        var now = Stopwatch.GetTimestamp();

        if (!force && lastMonitorPoll != 0 && now - lastMonitorPoll < MonitorRefreshTicks)
            return;

        lastMonitorPoll = now;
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

    /// <summary>Computes the adaptive high-refresh VRR preset (<c>Refresh - 3</c> on 90 Hz+ displays, otherwise 360).</summary>
    public int ResolveSpecialFpsPreset()
    {
        RefreshMonitors(false);

        if (monitors.Count == 0)
            return 360;

        var hz = monitors[Math.Clamp(screen.MonitorIndex, 0, monitors.Count - 1)].RefreshRate;
        return hz >= 90 ? Math.Max(60, hz - 3) : 360;
    }

    /// <summary>Formats the label for the adaptive high-refresh FPS preset button.</summary>
    public ReadOnlySpan<char> FormatSpecialFpsLabel()
    {
        var preset = ResolveSpecialFpsPreset();
        return preset != 360 ? text.Format("{0}*", preset) : "360";
    }

    /// <summary>Formats the active monitor index and refresh-rate label for the monitor button.</summary>
    public ReadOnlySpan<char> FormatMonitorLabel()
    {
        RefreshMonitors(false);

        if (monitors.Count == 0)
            return "Mon 1";

        var idx = Math.Clamp(screen.MonitorIndex, 0, monitors.Count - 1);
        var m = monitors[idx];

        if (monitors.Count == 1)
            return m.RefreshRate > 0
                ? text.Format("Mon 1  {0}x{1} {2}Hz", m.Size.X, m.Size.Y, m.RefreshRate)
                : text.Format("Mon 1  {0}x{1}", m.Size.X, m.Size.Y);

        return m.RefreshRate > 0
            ? text.Format("Mon {0}/{1}  {2}Hz", idx + 1, monitors.Count, m.RefreshRate)
            : text.Format("Mon {0}/{1}", idx + 1, monitors.Count);
    }

    private void CommitEdit()
    {
        var min = editTarget == EditTarget.Foreground ? WindowScreen.MinMaxFps : WindowScreen.MinBackgroundMaxFps;
        var value = int.TryParse(editBuffer, NumberStyles.None, CultureInfo.InvariantCulture, out var parsed)
            ? WindowScreen.NormalizeFpsCap(Math.Clamp(parsed, 0, MaxFpsCap), min)
            : 0;

        if (editTarget == EditTarget.Foreground) screen.MaxFps = value;
        else if (editTarget == EditTarget.Background) screen.BackgroundMaxFps = value;

        CancelEdit();
    }

    private enum EditTarget { None, Foreground, Background }
}
