namespace AlvorKit;

/// <summary>Manages borderless fullscreen, windowed restore bounds, and multi-monitor placement over GLFW.</summary>
[ExcludeFromCodeCoverage]
internal class GlfwWindowMode(Glfw glfw, GlfwWindow window)
{
    private bool isFullscreen;
    private bool isIconified = glfw.GetWindowAttrib(window, GlfwWindowHint.Iconified) != 0;
    private bool isMaximized = glfw.GetWindowAttrib(window, GlfwWindowHint.Maximized) != 0;
    private Vec2i windowedPosition;
    private Vec2i windowedSize;
    private MonitorCache monitorCache;

    /// <summary>Gets whether the window is currently in borderless fullscreen mode.</summary>
    internal bool IsFullscreen => isFullscreen;

    /// <summary>Gets the current AlvorKit window state represented by GLFW attributes.</summary>
    internal WindowState Current
    {
        get
        {
            if (isFullscreen)
                return WindowState.Fullscreen;
            if (isIconified)
                return WindowState.Minimized;
            if (isMaximized)
                return WindowState.Maximized;

            return WindowState.Normal;
        }
    }

    /// <summary>Applies a caller-provided AlvorKit window state to the GLFW window.</summary>
    internal void Set(WindowState value)
    {
        if (value == WindowState.Fullscreen)
        {
            EnterFullscreen(default);
            return;
        }

        if (isFullscreen)
            ExitFullscreen();

        if (Current == value)
            return;

        if (value == WindowState.Minimized)
        {
            glfw.IconifyWindow(window);
            isIconified = true;
        }
        else if (value == WindowState.Maximized)
        {
            glfw.MaximizeWindow(window);
            isIconified = false;
            isMaximized = true;
            InvalidateMonitorCache();
        }
        else if (value == WindowState.Normal)
        {
            glfw.RestoreWindow(window);
            isIconified = false;
            isMaximized = false;
            InvalidateMonitorCache();
        }
        else throw new ArgumentOutOfRangeException(nameof(value), value, "Window state must be a defined value.");
    }

    /// <summary>Populates <paramref name="destination"/> with all currently connected GLFW monitors.</summary>
    internal unsafe void GetMonitors(List<MonitorInfo> destination)
    {
        destination.Clear();
        var monitors = glfw.GetMonitors();
        var primary = glfw.GetPrimaryMonitor();

        for (var i = 0; i < monitors.Length; i++)
        {
            var m = monitors[i];
            glfw.GetMonitorName(m, out var name);
            glfw.GetMonitorPos(m, out var mx, out var my);
            var mode = glfw.GetVideoMode(m);
            var size = mode != null ? new Vec2i(mode->Width, mode->Height) : Vec2i.Zero;
            var refresh = mode != null ? mode->RefreshRate : 0;
            var label = string.IsNullOrWhiteSpace(name) ? $"Display {i + 1}" : name;
            destination.Add(new(label, i, (mx, my), size, refresh, m == primary));
        }
    }

    /// <summary>Invalidates cached monitor index and refresh rate after window movement or mode changes.</summary>
    internal void InvalidateMonitorCache() => monitorCache.Valid = false;

    /// <summary>Returns the cached zero-based index of the monitor currently hosting the window.</summary>
    internal int GetMonitorIndex()
    {
        EnsureMonitorCache();
        return monitorCache.Index;
    }

    /// <summary>Returns the cached monitor refresh rate in Hz without polling display settings per frame.</summary>
    internal int GetCachedRefreshRate()
    {
        EnsureMonitorCache();
        return monitorCache.RefreshHz;
    }

    /// <summary>Moves the window (preserving normal, maximized, or borderless fullscreen state) onto monitor
    /// <paramref name="index"/>.</summary>
    internal unsafe void SetMonitorIndex(int index)
    {
        var monitors = glfw.GetMonitors();

        if (monitors.IsEmpty)
            return;

        var target = monitors[Math.Clamp(index, 0, monitors.Length - 1)];

        if (isFullscreen)
        {
            EnterFullscreen(target);
            return;
        }

        var wasMaximized = isMaximized;

        if (wasMaximized)
            glfw.RestoreWindow(window);

        glfw.GetMonitorWorkarea(target, out var wx, out var wy, out var ww, out var wh);
        glfw.GetWindowFrameSize(window, out var fl, out var ft, out var fr, out var fb);
        glfw.GetWindowSize(window, out var curW, out var curH);
        var maxW = Math.Max(1, ww - Math.Max(0, fl) - Math.Max(0, fr));
        var maxH = Math.Max(1, wh - Math.Max(0, ft) - Math.Max(0, fb));
        var nextW = Math.Clamp(curW, 1, maxW);
        var nextH = Math.Clamp(curH, 1, maxH);
        var posX = wx + Math.Max(0, fl) + Math.Max(0, (maxW - nextW) / 2);
        var posY = wy + Math.Max(0, ft) + Math.Max(0, (maxH - nextH) / 2);

        glfw.SetWindowSize(window, nextW, nextH);
        glfw.SetWindowPos(window, posX, posY);
        windowedPosition = (posX, posY);
        windowedSize = (nextW, nextH);

        if (wasMaximized)
        {
            glfw.MaximizeWindow(window);
            isMaximized = true;
        }

        InvalidateMonitorCache();
    }

    /// <summary>Accepts a GLFW iconify callback and updates the cached observed state.</summary>
    internal void AcceptIconify(bool value) => isIconified = value;

    /// <summary>Accepts a GLFW maximize callback, updates cached state, and invalidates monitor placement.</summary>
    internal void AcceptMaximize(bool value)
    {
        isMaximized = value;
        InvalidateMonitorCache();
    }

    private unsafe void EnsureMonitorCache()
    {
        if (monitorCache.Valid)
            return;

        monitorCache.Valid = true;
        var monitors = glfw.GetMonitors();

        if (monitors.IsEmpty)
        {
            monitorCache.Index = 0;
            monitorCache.RefreshHz = 0;
            return;
        }

        var active = GlfwWindowMonitor.Find(glfw, window);
        monitorCache.Index = 0;

        for (var i = 0; i < monitors.Length; i++)
        {
            if (monitors[i] == active)
            {
                monitorCache.Index = i;
                break;
            }
        }

        var mode = glfw.GetVideoMode(active);
        monitorCache.RefreshHz = mode != null && mode->RefreshRate > 0 ? mode->RefreshRate : 0;
    }

    /// <summary>Applies borderless fullscreen covering the target monitor's full native rectangle without a display mode switch.</summary>
    private unsafe void EnterFullscreen(GlfwMonitor explicitMonitor)
    {
        if (isFullscreen && explicitMonitor == default)
            return;

        if (!isFullscreen)
        {
            if (isMaximized)
                glfw.RestoreWindow(window);

            glfw.GetWindowPos(window, out windowedPosition.X, out windowedPosition.Y);
            glfw.GetWindowSize(window, out windowedSize.X, out windowedSize.Y);
        }

        var monitor = explicitMonitor != default ? explicitMonitor : GlfwWindowMonitor.Find(glfw, window);
        glfw.GetMonitorPos(monitor, out var mx, out var my);
        var mode = glfw.GetVideoMode(monitor);

        if (mode == null)
            throw new InvalidOperationException("GLFW could not read the fullscreen monitor video mode.");

        isFullscreen = true;
        isIconified = false;
        isMaximized = false;
        glfw.SetWindowAttrib(window, GlfwWindowHint.Decorated, false);
        glfw.SetWindowPos(window, mx, my);
        glfw.SetWindowSize(window, mode->Width, mode->Height);
        InvalidateMonitorCache();
    }

    /// <summary>Restores window decorations and the bounds remembered before entering borderless fullscreen.</summary>
    private void ExitFullscreen()
    {
        isFullscreen = false;
        isIconified = false;
        isMaximized = false;
        glfw.SetWindowAttrib(window, GlfwWindowHint.Decorated, true);
        glfw.SetWindowPos(window, windowedPosition.X, windowedPosition.Y);
        glfw.SetWindowSize(window, windowedSize.X, windowedSize.Y);
        InvalidateMonitorCache();
    }

    private struct MonitorCache
    {
        public int Index;
        public int RefreshHz;
        public bool Valid;
    }
}
