namespace AlvorKit;

/// <summary>Pure geometry calculations for centering, normalizing, and restoring window placement.</summary>
internal static class WindowConfigMath
{
    internal const int MinimumClientWidth = 320;
    internal const int MinimumClientHeight = 200;

    /// <summary>Computes the default three-quarter work-area size centered on the supplied monitor work area.</summary>
    internal static WindowBounds CenterDefault(Vec2i workPosition, Vec2i workSize, WindowFrameInsets frame)
    {
        var maxClientWidth = Math.Max(1, workSize.X - frame.Horizontal);
        var maxClientHeight = Math.Max(1, workSize.Y - frame.Vertical);
        var clientWidth = Math.Clamp(workSize.X / 4 * 3, 1, maxClientWidth);
        var clientHeight = Math.Clamp(workSize.Y / 4 * 3, 1, maxClientHeight);
        var outerWidth = clientWidth + frame.Horizontal;
        var outerHeight = clientHeight + frame.Vertical;
        var outerX = workPosition.X + Math.Max(0, (workSize.X - outerWidth) / 2);
        var outerY = workPosition.Y + Math.Max(0, (workSize.Y - outerHeight) / 2);
        return new((outerX + frame.Left, outerY + frame.Top), (clientWidth, clientHeight));
    }

    /// <summary>Normalizes a windowed outer-frame rectangle relative to its monitor work area.</summary>
    internal static WindowConfig CaptureNormal(
        WindowBounds bounds,
        WindowFrameInsets frame,
        WindowMonitorArea monitor,
        VSyncMode vsync,
        int maxFps,
        int backgroundMaxFps)
    {
        var workWidth = Math.Max(1, monitor.WorkSize.X);
        var workHeight = Math.Max(1, monitor.WorkSize.Y);
        var outerX = bounds.ClientPosition.X - frame.Left;
        var outerY = bounds.ClientPosition.Y - frame.Top;
        var outerWidth = bounds.ClientSize.X + frame.Horizontal;
        var outerHeight = bounds.ClientSize.Y + frame.Vertical;
        var position = new Vec2(
            (outerX - monitor.WorkPosition.X) / (float)workWidth,
            (outerY - monitor.WorkPosition.Y) / (float)workHeight);
        var size = new Vec2(outerWidth / (float)workWidth, outerHeight / (float)workHeight);
        return new(WindowState.Normal, monitor.Name, monitor.Index, position, size, vsync, Math.Max(0, maxFps), Math.Max(0, backgroundMaxFps));
    }

    /// <summary>Creates a mode-only config for maximized or fullscreen states without proportional bounds.</summary>
    internal static WindowConfig CaptureMode(
        WindowState mode,
        WindowMonitorArea monitor,
        VSyncMode vsync,
        int maxFps,
        int backgroundMaxFps) =>
        new(mode, monitor.Name, monitor.Index, null, null, vsync, Math.Max(0, maxFps), Math.Max(0, backgroundMaxFps));

    /// <summary>Selects the saved monitor by index and name, falling back to name match and then the primary monitor.</summary>
    internal static WindowMonitorArea ResolveMonitor(
        ReadOnlySpan<WindowMonitorArea> monitors,
        int primaryIndex,
        string savedName,
        int savedIndex)
    {
        var fallbackIndex = Math.Clamp(primaryIndex, 0, monitors.Length - 1);

        if ((uint)savedIndex < (uint)monitors.Length)
        {
            var candidate = monitors[savedIndex];

            if (string.IsNullOrEmpty(savedName) || string.Equals(candidate.Name, savedName, StringComparison.Ordinal))
                return candidate;
        }

        if (!string.IsNullOrEmpty(savedName))
        {
            for (var i = 0; i < monitors.Length; i++)
            {
                if (string.Equals(monitors[i].Name, savedName, StringComparison.Ordinal))
                    return monitors[i];
            }
        }

        return monitors[fallbackIndex];
    }

    /// <summary>Finds the monitor containing the largest overlap with the window, or the nearest monitor if off-screen.</summary>
    internal static WindowMonitorArea FindMonitorForWindow(
        ReadOnlySpan<WindowMonitorArea> monitors,
        int primaryIndex,
        WindowBounds bounds,
        WindowFrameInsets frame)
    {
        var outerMin = new Vec2(bounds.ClientPosition.X - frame.Left, bounds.ClientPosition.Y - frame.Top);
        var outerSize = new Vec2(bounds.ClientSize.X + frame.Horizontal, bounds.ClientSize.Y + frame.Vertical);
        var outerMax = outerMin + outerSize;
        var center = (outerMin + outerMax) * 0.5f;
        var selected = monitors[Math.Clamp(primaryIndex, 0, monitors.Length - 1)];
        var bestArea = -1f;
        var nearestDistance = float.PositiveInfinity;

        for (var i = 0; i < monitors.Length; i++)
        {
            var monitor = monitors[i];
            var min = new Vec2(monitor.WorkPosition.X, monitor.WorkPosition.Y);
            var max = min + new Vec2(monitor.WorkSize.X, monitor.WorkSize.Y);
            var overlap = Vec2.Max(Vec2.Zero, Vec2.Min(outerMax, max) - Vec2.Max(outerMin, min));
            var area = overlap.X * overlap.Y;
            var nearest = Vec2.Clamp(center, min, max);
            var distance = Vec2.DistanceSquared(center, nearest);

            if (area > bestArea || (area == bestArea && distance < nearestDistance))
            {
                selected = monitor;
                bestArea = area;
                nearestDistance = distance;
            }
        }

        return selected;
    }

    /// <summary>Converts saved proportional bounds into clamped client bounds inside <paramref name="monitor"/>.</summary>
    internal static WindowBounds ResolveNormalBounds(
        WindowConfig config,
        WindowMonitorArea monitor,
        WindowFrameInsets frame)
    {
        if (config.Position == null || config.Size == null)
            return CenterDefault(monitor.WorkPosition, monitor.WorkSize, frame);

        var position = config.Position.Value;
        var size = config.Size.Value;

        if (!IsFinite(position) || !IsFinite(size) || size.X <= 0f || size.Y <= 0f)
            return CenterDefault(monitor.WorkPosition, monitor.WorkSize, frame);

        var maxOuterWidth = Math.Max(1, monitor.WorkSize.X);
        var maxOuterHeight = Math.Max(1, monitor.WorkSize.Y);
        var minOuterWidth = Math.Min(maxOuterWidth, MinimumClientWidth + frame.Horizontal);
        var minOuterHeight = Math.Min(maxOuterHeight, MinimumClientHeight + frame.Vertical);
        var scaledWidth = (int)MathF.Round(size.X * maxOuterWidth);
        var scaledHeight = (int)MathF.Round(size.Y * maxOuterHeight);
        var outerWidth = Math.Clamp(scaledWidth, minOuterWidth, maxOuterWidth);
        var outerHeight = Math.Clamp(scaledHeight, minOuterHeight, maxOuterHeight);
        var clientWidth = Math.Max(1, outerWidth - frame.Horizontal);
        var clientHeight = Math.Max(1, outerHeight - frame.Vertical);
        var rawOuterX = monitor.WorkPosition.X + (int)MathF.Round(position.X * maxOuterWidth);
        var rawOuterY = monitor.WorkPosition.Y + (int)MathF.Round(position.Y * maxOuterHeight);
        var maxOuterX = monitor.WorkPosition.X + Math.Max(0, maxOuterWidth - outerWidth);
        var maxOuterY = monitor.WorkPosition.Y + Math.Max(0, maxOuterHeight - outerHeight);
        var outerX = Math.Clamp(rawOuterX, monitor.WorkPosition.X, maxOuterX);
        var outerY = Math.Clamp(rawOuterY, monitor.WorkPosition.Y, maxOuterY);
        return new((outerX + frame.Left, outerY + frame.Top), (clientWidth, clientHeight));
    }

    private static bool IsFinite(Vec2 value) => float.IsFinite(value.X) && float.IsFinite(value.Y);
}
