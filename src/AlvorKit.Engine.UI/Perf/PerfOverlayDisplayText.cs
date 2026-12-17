namespace AlvorKit;

/// <summary>Formats monitor and FPS preset labels for <see cref="PerfOverlayWindowState"/>.</summary>
internal static class PerfOverlayDisplayText
{
    internal static ReadOnlySpan<char> FormatCompactMonitor(RootText text, List<MonitorInfo> monitors, int monitorIndex)
    {
        if (monitors.Count == 0)
            return "Mon 1";

        var idx = Math.Clamp(monitorIndex, 0, monitors.Count - 1);
        var m = monitors[idx];

        if (monitors.Count == 1)
            return m.RefreshRate > 0
                ? text.Format("Mon 1  {0}x{1} {2}Hz", m.Size.X, m.Size.Y, m.RefreshRate)
                : text.Format("Mon 1  {0}x{1}", m.Size.X, m.Size.Y);

        return m.RefreshRate > 0
            ? text.Format("Mon {0}/{1}  {2}Hz", idx + 1, monitors.Count, m.RefreshRate)
            : text.Format("Mon {0}/{1}", idx + 1, monitors.Count);
    }

    internal static ReadOnlySpan<char> FormatDetailedMonitor(RootText text, List<MonitorInfo> monitors, int monitorIndex)
    {
        if (monitors.Count == 0)
            return "Monitor 1";

        var idx = Math.Clamp(monitorIndex, 0, monitors.Count - 1);
        var m = monitors[idx];

        if (monitors.Count == 1)
            return m.RefreshRate > 0
                ? text.Format("Monitor 1 · {0}x{1} {2}Hz", m.Size.X, m.Size.Y, m.RefreshRate)
                : text.Format("Monitor 1 · {0}x{1}", m.Size.X, m.Size.Y);

        return m.RefreshRate > 0
            ? text.Format("Monitor {0}/{1} · {2}x{3} {4}Hz", idx + 1, monitors.Count, m.Size.X, m.Size.Y, m.RefreshRate)
            : text.Format("Monitor {0}/{1} · {2}x{3}", idx + 1, monitors.Count, m.Size.X, m.Size.Y);
    }
}
