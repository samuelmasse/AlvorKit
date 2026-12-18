namespace AlvorKit;

/// <summary>Restores, tracks, and saves GLFW window placement, VSync mode, and FPS limits across desktop launches.</summary>
internal class WindowConfigTracker(
    Glfw glfw,
    GlfwWindow window,
    IWindowHost host,
    WindowScreen screen,
    Log log,
    string filePath)
{
    private readonly List<WindowMonitorArea> monitorScratch = [];
    private WindowState lastNonMinimizedMode = WindowState.Normal;
    private WindowConfig? lastNormalConfig;
    private WindowMonitorArea? lastKnownMonitor;
    private bool attached;

    /// <summary>Loads persisted window config from disk if present and applies it before the window is shown.</summary>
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
            log.Warn("Could not read window config from '{0}': {1}", filePath, ex.Message);
            CaptureLiveState(primaryIndex);
            return;
        }

        if (!WindowConfigStore.TryParse(text, out var config))
        {
            log.Warn("Ignoring invalid window config file '{0}'.", filePath);
            CaptureLiveState(primaryIndex);
            return;
        }

        ApplyConfig(config, primaryIndex);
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

    /// <summary>Creates <c>Window.toml</c> on first launch if it does not yet exist.</summary>
    internal void MaterializeIfMissing()
    {
        if (File.Exists(filePath))
            return;

        if (TrySnapshotMonitors(out var primaryIndex))
            CaptureLiveState(primaryIndex);

        var config = BuildConfigToSave();

        if (config != null)
            WriteAtomic(config);
    }

    /// <summary>Detaches event handlers and persists the final non-minimized window configuration to disk.</summary>
    internal void Save()
    {
        Detach();

        if (TrySnapshotMonitors(out var primaryIndex))
            CaptureLiveState(primaryIndex);

        var config = BuildConfigToSave();

        if (config != null)
            WriteAtomic(config);
    }

    private void WriteAtomic(WindowConfig config)
    {
        try
        {
            var directory = Path.GetDirectoryName(filePath);

            if (!string.IsNullOrEmpty(directory))
                Directory.CreateDirectory(directory);

            var temp = filePath + ".tmp";
            File.WriteAllText(temp, WindowConfigStore.Serialize(config), Encoding.UTF8);
            File.Move(temp, filePath, true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            log.Warn("Could not write window config to '{0}': {1}", filePath, ex.Message);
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

    private void ApplyConfig(WindowConfig config, int primaryIndex)
    {
        var monitors = CollectionsMarshal.AsSpan(monitorScratch);
        var targetMonitor = WindowConfigMath.ResolveMonitor(monitors, primaryIndex, config.Monitor, config.MonitorIndex);
        var frame = ReadFrameInsets();
        var bounds = config.Mode == WindowState.Normal
            ? WindowConfigMath.ResolveNormalBounds(config, targetMonitor, frame)
            : WindowConfigMath.CenterDefault(targetMonitor.WorkPosition, targetMonitor.WorkSize, frame);

        glfw.SetWindowSize(window, bounds.ClientSize.X, bounds.ClientSize.Y);
        glfw.SetWindowPos(window, bounds.ClientPosition.X, bounds.ClientPosition.Y);
        screen.Size = host.ClientSize;
        screen.VSyncMode = config.VSync;
        screen.MaxFps = config.MaxFps;
        screen.BackgroundMaxFps = config.BackgroundMaxFps;

        lastKnownMonitor = targetMonitor;
        lastNonMinimizedMode = config.Mode;
        lastNormalConfig = WindowConfigMath.CaptureNormal(bounds, frame, targetMonitor, screen.VSyncMode, screen.MaxFps, screen.BackgroundMaxFps);

        if (config.Mode == WindowState.Maximized)
            screen.Maximize();
        else if (config.Mode == WindowState.Fullscreen)
            screen.IsFullscreen = true;
    }

    private void CaptureLiveState(int primaryIndex)
    {
        var liveMode = ResolveLiveMode();

        if (liveMode == WindowState.Minimized)
            return;

        lastNonMinimizedMode = liveMode;
        var frame = liveMode == WindowState.Fullscreen ? default : ReadFrameInsets();
        var bounds = ReadClientBounds();
        var monitor = WindowConfigMath.FindMonitorForWindow(CollectionsMarshal.AsSpan(monitorScratch), primaryIndex, bounds, frame);
        lastKnownMonitor = monitor;

        if (liveMode == WindowState.Normal && bounds.ClientSize.X > 0 && bounds.ClientSize.Y > 0)
            lastNormalConfig = WindowConfigMath.CaptureNormal(bounds, frame, monitor, screen.VSyncMode, screen.MaxFps, screen.BackgroundMaxFps);
    }

    private WindowConfig? BuildConfigToSave()
    {
        if (lastNonMinimizedMode == WindowState.Normal && lastNormalConfig != null)
            return lastNormalConfig with { VSync = screen.VSyncMode, MaxFps = screen.MaxFps, BackgroundMaxFps = screen.BackgroundMaxFps };

        if (lastKnownMonitor == null)
            return null;

        return WindowConfigMath.CaptureMode(lastNonMinimizedMode, lastKnownMonitor.Value, screen.VSyncMode, screen.MaxFps, screen.BackgroundMaxFps);
    }

    private WindowState ResolveLiveMode()
    {
        if (host.IsFullscreen || host.WindowState == WindowState.Fullscreen)
            return WindowState.Fullscreen;

        if (host.WindowState == WindowState.Minimized || glfw.GetWindowAttrib(window, GlfwWindowHint.Iconified) != 0)
            return WindowState.Minimized;

        if (host.WindowState == WindowState.Maximized || glfw.GetWindowAttrib(window, GlfwWindowHint.Maximized) != 0)
            return WindowState.Maximized;

        return WindowState.Normal;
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
