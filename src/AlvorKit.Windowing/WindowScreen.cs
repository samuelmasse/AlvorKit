namespace AlvorKit;

/// <summary>Exposes screen display mode, monitor selection, VSync, frame-rate capping, title, and close operations.</summary>
public class WindowScreen(WindowLoop window)
{
    /// <summary>Minimum positive foreground frame-rate cap in FPS (<c>0</c> disables capping).</summary>
    public const int MinMaxFps = 30;

    /// <summary>Minimum positive background frame-rate cap in FPS (<c>0</c> matches foreground).</summary>
    public const int MinBackgroundMaxFps = 15;

    /// <summary>Gets whether the window is exiting.</summary>
    public bool IsExiting => window.Close.IsExiting;

    /// <summary>
    /// Gets the current window state (<see cref="WindowState.Normal"/>, <see cref="WindowState.Maximized"/>,
    /// <see cref="WindowState.Minimized"/>, or <see cref="WindowState.Fullscreen"/>).
    /// </summary>
    public WindowState WindowState => window.Host.WindowState;

    /// <summary>Gets or sets whether the window is borderless fullscreen.</summary>
    public bool IsFullscreen
    {
        get => window.Toggle.IsFullscreen;
        set
        {
            if (window.Toggle.IsFullscreen != value)
                window.Toggle.ToggleFullscreen();
        }
    }

    /// <summary>Gets or sets the user's preferred presentation synchronization mode.</summary>
    public VSyncMode VSyncMode
    {
        get => window.Toggle.VSyncMode;
        set => window.Toggle.VSyncMode = value;
    }

    /// <summary>Gets or sets the foreground frame-rate cap in frames per second (0 disables capping; positive values enforce <see cref="MinMaxFps"/>).</summary>
    public int MaxFps
    {
        get => window.Host.MaxFps;
        set => window.Host.MaxFps = NormalizeFpsCap(value, MinMaxFps);
    }

    /// <summary>
    /// Gets or sets the unfocused background frame-rate cap in frames per second
    /// (0 matches foreground; positive values enforce <see cref="MinBackgroundMaxFps"/>).
    /// </summary>
    public int BackgroundMaxFps
    {
        get => window.Host.BackgroundMaxFps;
        set => window.Host.BackgroundMaxFps = NormalizeFpsCap(value, MinBackgroundMaxFps);
    }

    /// <summary>Gets or sets the zero-based display index hosting the window.</summary>
    public int MonitorIndex
    {
        get => window.Host.MonitorIndex;
        set => window.Host.MonitorIndex = value;
    }

    /// <summary>Gets whether the host window currently has input focus.</summary>
    public bool IsFocused => window.Decoration.IsFocused;

    /// <summary>Gets or sets whether the window is visible.</summary>
    public bool IsVisible
    {
        get => window.Decoration.IsVisible;
        set => window.Decoration.IsVisible = value;
    }

    /// <summary>Gets or sets the window title.</summary>
    public string Title
    {
        get => window.Decoration.Title;
        set => window.Decoration.Title = value;
    }

    /// <summary>Gets or sets an optional guard evaluated on OS window close requests; returning false cancels the close.</summary>
    public Func<bool>? BeforeClose { get => window.Close.BeforeClose; set => window.Close.BeforeClose = value; }

    /// <summary>Sets the drawable client size.</summary>
    public Vec2u Size
    {
        set => window.Physical.Size = value;
    }

    /// <summary>Gets the current monitor work-area size in drawable pixels.</summary>
    public Vec2u MonitorSize => window.Physical.MonitorSize;

    /// <summary>Gets the window horizontal content scale.</summary>
    public float MonitorScale => window.Physical.MonitorScale;

    /// <summary>Populates <paramref name="destination"/> with all currently connected displays.</summary>
    public void GetMonitors(List<MonitorInfo> destination)
    {
        ArgumentNullException.ThrowIfNull(destination);
        window.Host.GetMonitors(destination);
    }

    /// <summary>Sets the window icon from RGBA pixels.</summary>
    public void SetIcon(Vec2u size, ReadOnlySpan<Vec4u8> pixels) => window.Decoration.SetIcon(size, pixels);

    /// <summary>Sets the window icon from one or more multi-resolution RGBA candidate images.</summary>
    public void SetIcons(ReadOnlySpan<WindowIconImage> images) => window.Decoration.SetIcons(images);

    /// <summary>Maximizes the window, leaving fullscreen if necessary.</summary>
    public void Maximize() => window.Toggle.Maximize();

    /// <summary>Restores the window to normal windowed mode, leaving fullscreen or maximized if active.</summary>
    public void Restore() => window.Toggle.Restore();

    /// <summary>Toggles borderless fullscreen mode.</summary>
    public void ToggleFullscreen() => window.Toggle.ToggleFullscreen();

    /// <summary>Toggles presentation synchronization between <see cref="VSyncMode.Off"/> and <see cref="VSyncMode.On"/>.</summary>
    public void CycleVSyncMode() => window.Toggle.CycleVSync();

    /// <summary>Normalizes a frame-rate cap so <c>0</c> remains uncapped and any positive cap is at least <paramref name="minPositive"/>.</summary>
    public static int NormalizeFpsCap(int value, int minPositive) =>
        value <= 0 ? 0 : Math.Max(minPositive, value);

    /// <summary>Steps a frame-rate cap by <paramref name="delta"/>, jumping cleanly between <c>0</c> (uncapped) and <paramref name="minPositive"/>.</summary>
    public static int StepFpsCap(int current, int delta, int minPositive, int max)
    {
        if (delta > 0)
            return current <= 0 ? minPositive : Math.Clamp(current + delta, minPositive, max);

        if (delta < 0)
            return current <= minPositive ? 0 : Math.Max(minPositive, current + delta);

        return current <= 0 ? 0 : Math.Clamp(current, minPositive, max);
    }

    /// <summary>Computes default VSync and FPS cap settings (<see cref="VSyncMode.Off"/>, uncapped foreground, 30 FPS background).</summary>
    public static (VSyncMode VSync, int MaxFps, int BackgroundMaxFps) ResolveOptimalDefaults() =>
        (VSyncMode.Off, 0, 30);

    /// <summary>Applies default VSync and FPS cap settings (<see cref="VSyncMode.Off"/>, uncapped foreground, 30 FPS background).</summary>
    public void ApplyOptimalDefaults()
    {
        var (vsync, maxFps, bgMaxFps) = ResolveOptimalDefaults();
        VSyncMode = vsync;
        MaxFps = maxFps;
        BackgroundMaxFps = bgMaxFps;
    }

    /// <summary>Requests that the window close.</summary>
    public void Close() => window.Close.Close();
}
