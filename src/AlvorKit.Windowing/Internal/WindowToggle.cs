namespace AlvorKit;

/// <summary>Tracks borderless fullscreen and presentation synchronization state.</summary>
internal class WindowToggle(IWindowHost window)
{
    private WindowState previousState = window.WindowState;
    private VSyncMode vsyncMode = window.VSyncMode;
    private bool isVSyncForced;
    private bool isFullscreen = window.IsFullscreen;

    /// <summary>Gets whether the window is tracked as borderless fullscreen.</summary>
    internal bool IsFullscreen => isFullscreen;

    /// <summary>Gets or sets the user's preferred presentation synchronization mode.</summary>
    internal VSyncMode VSyncMode
    {
        get => vsyncMode;
        set
        {
            if (!Enum.IsDefined(value))
                throw new ArgumentOutOfRangeException(nameof(value), value, "VSync mode must be a defined value.");

            if (vsyncMode == value)
                return;

            vsyncMode = value;
            ApplyEffectiveVSync();
        }
    }

    /// <summary>Maximizes the host and restores the effective sync mode when leaving fullscreen.</summary>
    internal void Maximize()
    {
        var wasFullscreen = isFullscreen;
        isFullscreen = false;
        window.WindowState = WindowState.Maximized;

        if (wasFullscreen)
            ApplyEffectiveVSync();
    }

    /// <summary>Restores the host to normal windowed state, leaving fullscreen or maximized if active.</summary>
    internal void Restore()
    {
        var wasFullscreen = isFullscreen;
        isFullscreen = false;
        window.WindowState = WindowState.Normal;

        if (wasFullscreen)
            ApplyEffectiveVSync();
    }

    /// <summary>Toggles borderless fullscreen, publishing the new state before native resize callbacks fire.</summary>
    internal void ToggleFullscreen()
    {
        if (isFullscreen)
        {
            isFullscreen = false;
            window.WindowState = previousState;
        }
        else
        {
            previousState = window.WindowState;
            isFullscreen = true;

            if (window.WindowState == WindowState.Maximized)
                window.WindowState = WindowState.Normal;

            window.WindowState = WindowState.Fullscreen;
        }

        ApplyEffectiveVSync();
    }

    /// <summary>Toggles presentation synchronization between <see cref="VSyncMode.Off"/> and <see cref="VSyncMode.On"/>.</summary>
    internal void CycleVSync() => VSyncMode = vsyncMode == VSyncMode.Off ? VSyncMode.On : VSyncMode.Off;

    /// <summary>Temporarily enforces FIFO VSync while unfocused without overwriting the user's preference.</summary>
    internal void ApplyFocusVSync(bool isFocused)
    {
        var shouldForceVSync = !isFocused;

        if (isVSyncForced == shouldForceVSync)
            return;

        isVSyncForced = shouldForceVSync;
        ApplyEffectiveVSync();
    }

    private void ApplyEffectiveVSync()
    {
        var effective = isVSyncForced && vsyncMode != VSyncMode.On ? VSyncMode.On : vsyncMode;
        window.VSyncMode = effective;
    }
}
