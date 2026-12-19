namespace AlvorKit;

/// <summary>Auto-hides the OS cursor and suppresses UI pointer hover on gamepad activity or optional idle timeouts.</summary>
[Root]
public class RootUiCursor(
    RootScreen screen,
    RootInput input,
    RootMouse mouse,
    RootInputActions actions,
    RootUi ui)
{
    private CursorState state;

    /// <summary>Gets whether the cursor is currently hidden by this controller.</summary>
    public bool IsHidden => state.Hidden;

    /// <summary>Gets whether gamepad input is keeping the cursor hidden until pointer activity resumes.</summary>
    public bool IsHiddenByGamepad => state.HiddenByGamepad;

    /// <summary>Gets the active idle auto-hide delay in seconds, or 0 when idle hiding is disabled.</summary>
    public double IdleHideDelay => state.IdleHideDelay;

    /// <summary>Sets the idle auto-hide delay in seconds, or 0 to disable idle hiding while preserving gamepad hiding.</summary>
    public void SetIdleHideDelay(double seconds)
    {
        var invalid = seconds < 0.0 || double.IsNaN(seconds) || double.IsInfinity(seconds);

        if (invalid)
            throw new ArgumentOutOfRangeException(nameof(seconds), seconds, "Idle hide delay must be finite and non-negative.");

        if (state.IdleHideDelay == seconds)
            return;

        state.IdleHideDelay = seconds;
        state.IdleSeconds = 0.0;

        if (seconds == 0.0 && !state.HiddenByGamepad && !IsCaptured())
            Apply(false);
    }

    /// <summary>Disables idle auto-hiding while keeping gamepad-driven hiding intact.</summary>
    public void ClearIdleHide() => SetIdleHideDelay(0.0);

    /// <summary>Reveals the cursor and clears gamepad and idle hide state unless pointer capture is active.</summary>
    public void Show()
    {
        Release();

        if (input.CursorMode == CursorMode.Hidden)
            input.CursorMode = CursorMode.Normal;
    }

    /// <summary>Restores any cursor hiding owned by this controller and clears transient hide state.</summary>
    public void Release()
    {
        state.HiddenByGamepad = false;
        state.IdleSeconds = 0.0;

        if (IsCaptured())
        {
            ReleaseOwnedHidden();
            return;
        }

        Apply(false);
    }

    /// <summary>Advances gamepad and idle cursor hiding before UI pointer hit-testing and dispatch run.</summary>
    public void Update(double delta)
    {
        var dt = Math.Max(0.0, delta);
        var devices = actions.Devices;
        var pointerActive = devices.HasPointerActivity || mouse.IsMainDown() || mouse.IsSecondaryDown();

        if (IsCaptured())
        {
            UpdateCaptured(devices.HasGamepadActivity, pointerActive);
            return;
        }

        if (!screen.IsFocused)
        {
            state.IdleSeconds = 0.0;
            Apply(false);
            return;
        }

        if (devices.HasGamepadActivity)
        {
            state.HiddenByGamepad = true;
            state.IdleSeconds = 0.0;
            Apply(true);
            return;
        }

        if (pointerActive)
        {
            state.HiddenByGamepad = false;
            state.IdleSeconds = 0.0;
            Apply(false);
            return;
        }

        if (state.HiddenByGamepad)
        {
            state.IdleSeconds = 0.0;
            Apply(true);
            return;
        }

        if (state.IdleHideDelay <= 0.0)
        {
            state.IdleSeconds = 0.0;
            Apply(false);
            return;
        }

        state.IdleSeconds += dt;
        Apply(state.IdleSeconds >= state.IdleHideDelay);
    }

    private void UpdateCaptured(bool gamepadActive, bool pointerActive)
    {
        ReleaseOwnedHidden();
        state.IdleSeconds = 0.0;

        if (!screen.IsFocused)
            return;

        if (gamepadActive)
            state.HiddenByGamepad = true;
        else if (pointerActive)
            state.HiddenByGamepad = false;
    }

    private void Apply(bool hide)
    {
        if (state.Hidden == hide)
            return;

        state.Hidden = hide;
        input.CursorMode = hide ? CursorMode.Hidden : CursorMode.Normal;
        ui.Mouse.IsSuppressed = hide;
    }

    private void ReleaseOwnedHidden()
    {
        if (!state.Hidden)
            return;

        state.Hidden = false;
        ui.Mouse.IsSuppressed = false;
    }

    private bool IsCaptured() => input.CursorMode is CursorMode.Disabled or CursorMode.Captured;

    private struct CursorState
    {
        public double IdleHideDelay;
        public double IdleSeconds;
        public bool HiddenByGamepad;
        public bool Hidden;
    }
}
