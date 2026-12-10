namespace AlvorKit;

/// <summary>Restores, tracks, and saves GLFW window placement across desktop launches.</summary>
/// <param name="glfw">GLFW binding used to inspect monitors and apply window bounds.</param>
/// <param name="window">Native GLFW window handle owned by the host loop.</param>
/// <param name="host">Window host supplying state transitions and move/resize events.</param>
/// <param name="screen">High-level screen controller used to sync size, maximize, and fullscreen state.</param>
/// <param name="log">Diagnostic logger used when saved placement files cannot be read or written.</param>
/// <param name="filePath">Target TOML file path where window placement is persisted.</param>
internal class WindowPlacementTracker(
    Glfw glfw,
    GlfwWindow window,
    IWindowHost host,
    WindowScreen screen,
    Log log,
    string filePath)
{
    private readonly List<WindowMonitorArea> monitorScratch = [];
    private WindowState lastNonMinimizedMode = WindowState.Normal;
    private WindowPlacement? lastNormalPlacement;
    private WindowMonitorArea? lastKnownMonitor;
    private bool attached;

    /// <summary>Loads persisted placement from disk if present and applies it before the window is shown.</summary>
    internal void Restore()
    {
        if (!TrySnapshotMonitors(out var primaryIndex))
            return;

        if (!File.Exists(filePath))
        {
            CaptureLiveState(primaryIndex);
            return;
        }

        string text;

        try
        {
            text = File.ReadAllText(filePath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            log.Warn("Could not read window placement from '{0}': {1}", filePath, ex.Message);
            CaptureLiveState(primaryIndex);
            return;
        }

        if (!WindowPlacementStore.TryParse(text, out var placement))
        {
            log.Warn("Ignoring invalid window placement file '{0}'.", filePath);
            CaptureLiveState(primaryIndex);
            return;
        }

        ApplyPlacement(placement, primaryIndex);
    }

    /// <summary>Subscribes to window move and resize events so normal bounds stay recorded before maximize or minimize.</summary>
    internal void Attach()
    {
        if (attached)
            return;

        attached = true;
        host.Move += OnWindowMoved;
        host.Resize += OnWindowResized;
    }

    /// <summary>Detaches event handlers and persists the final non-minimized window placement to disk.</summary>
    internal void Save()
    {
        Detach();

        if (TrySnapshotMonitors(out var primaryIndex))
            CaptureLiveState(primaryIndex);

        var placement = BuildPlacementToSave();

        if (placement == null)
            return;

        try
        {
            var directory = Path.GetDirectoryName(filePath);

            if (!string.IsNullOrEmpty(directory))
                Directory.CreateDirectory(directory);

            File.WriteAllText(filePath, WindowPlacementStore.Serialize(placement));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            log.Warn("Could not write window placement to '{0}': {1}", filePath, ex.Message);
        }
    }

    private void Detach()
    {
        if (!attached)
            return;

        attached = false;
        host.Move -= OnWindowMoved;
        host.Resize -= OnWindowResized;
    }

    private void OnWindowMoved(WindowPositionEvent _) => RecordLiveState();

    private void OnWindowResized(WindowResizeEvent _) => RecordLiveState();

    private void RecordLiveState()
    {
        if (TrySnapshotMonitors(out var primaryIndex))
            CaptureLiveState(primaryIndex);
    }

    private void ApplyPlacement(WindowPlacement placement, int primaryIndex)
    {
        var monitors = CollectionsMarshal.AsSpan(monitorScratch);
        var targetMonitor = WindowPlacementMath.ResolveMonitor(monitors, primaryIndex, placement.Monitor, placement.MonitorIndex);
        var frame = ReadFrameInsets();
        var bounds = placement.Mode == WindowState.Normal
            ? WindowPlacementMath.ResolveNormalBounds(placement, targetMonitor, frame)
            : WindowPlacementMath.CenterDefault(targetMonitor.WorkPosition, targetMonitor.WorkSize, frame);

        glfw.SetWindowSize(window, bounds.ClientSize.X, bounds.ClientSize.Y);
        glfw.SetWindowPos(window, bounds.ClientPosition.X, bounds.ClientPosition.Y);
        screen.Size = host.ClientSize;

        lastKnownMonitor = targetMonitor;
        lastNonMinimizedMode = placement.Mode;
        lastNormalPlacement = WindowPlacementMath.CaptureNormal(bounds, frame, targetMonitor);

        if (placement.Mode == WindowState.Maximized)
            screen.Maximize();
        else if (placement.Mode == WindowState.Fullscreen)
            screen.IsFullscreen = true;
    }

    private void CaptureLiveState(int primaryIndex)
    {
        var liveMode = ResolveLiveMode();

        if (liveMode == WindowState.Minimized)
            return;

        lastNonMinimizedMode = liveMode;
        var frame = ReadFrameInsets();
        var bounds = ReadClientBounds();
        var monitor = ResolveCurrentMonitor(primaryIndex, bounds, frame);
        lastKnownMonitor = monitor;

        if (liveMode == WindowState.Normal && bounds.ClientSize.X > 0 && bounds.ClientSize.Y > 0)
            lastNormalPlacement = WindowPlacementMath.CaptureNormal(bounds, frame, monitor);
    }

    private WindowPlacement? BuildPlacementToSave()
    {
        if (lastNonMinimizedMode == WindowState.Normal)
            return lastNormalPlacement;

        if (lastKnownMonitor == null)
            return null;

        return WindowPlacementMath.CaptureMode(lastNonMinimizedMode, lastKnownMonitor.Value);
    }

    private WindowState ResolveLiveMode()
    {
        if (host.IsFullscreen || host.WindowState == WindowState.Fullscreen)
            return WindowState.Fullscreen;

        var isMinimized = host.WindowState == WindowState.Minimized || glfw.GetWindowAttrib(window, GlfwWindowHint.Iconified) != 0;

        if (isMinimized)
            return WindowState.Minimized;

        var isMaximized = host.WindowState == WindowState.Maximized || glfw.GetWindowAttrib(window, GlfwWindowHint.Maximized) != 0;

        if (isMaximized)
            return WindowState.Maximized;

        return WindowState.Normal;
    }

    private WindowMonitorArea ResolveCurrentMonitor(int primaryIndex, WindowBounds bounds, WindowFrameInsets frame)
    {
        var monitors = CollectionsMarshal.AsSpan(monitorScratch);
        var attachedMonitor = glfw.GetWindowMonitor(window);

        if (attachedMonitor != default)
        {
            var rawMonitors = glfw.GetMonitors();

            for (var i = 0; i < rawMonitors.Length && i < monitors.Length; i++)
            {
                if (rawMonitors[i] == attachedMonitor)
                    return monitors[i];
            }
        }

        return WindowPlacementMath.FindMonitorForWindow(monitors, primaryIndex, bounds, frame);
    }

    private bool TrySnapshotMonitors(out int primaryIndex)
    {
        monitorScratch.Clear();
        var raw = glfw.GetMonitors();

        if (raw.IsEmpty)
        {
            primaryIndex = 0;
            return false;
        }

        var primary = glfw.GetPrimaryMonitor();
        primaryIndex = 0;

        for (var i = 0; i < raw.Length; i++)
        {
            if (raw[i] == primary)
                primaryIndex = i;

            glfw.GetMonitorWorkarea(raw[i], out var x, out var y, out var width, out var height);
            glfw.GetMonitorName(raw[i], out var name);
            monitorScratch.Add(new(name ?? string.Empty, i, (x, y), (Math.Max(1, width), Math.Max(1, height))));
        }

        return true;
    }

    private WindowBounds ReadClientBounds()
    {
        glfw.GetWindowPos(window, out var x, out var y);
        glfw.GetWindowSize(window, out var width, out var height);
        return new((x, y), (width, height));
    }

    private WindowFrameInsets ReadFrameInsets()
    {
        glfw.GetWindowFrameSize(window, out var left, out var top, out var right, out var bottom);
        return new(Math.Max(0, left), Math.Max(0, top), Math.Max(0, right), Math.Max(0, bottom));
    }
}
