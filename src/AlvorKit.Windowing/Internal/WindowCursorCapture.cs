namespace AlvorKit;

/// <summary>Coordinates requested cursor mode with focus loss and deferred click-or-key recapture.</summary>
internal class WindowCursorCapture
{
    private const KeyModifiers NonRecaptureModifiers = KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Super;

    private readonly IWindowHost window;
    private readonly Action onCaptureChanged;
    private CursorMode requestedMode;
    private bool captureSuspended;
    private uint absorbedButtonsMask;

    /// <summary>Creates a cursor-capture controller around a window host.</summary>
    internal WindowCursorCapture(IWindowHost window, Action onCaptureChanged)
    {
        this.window = window;
        this.onCaptureChanged = onCaptureChanged;
        requestedMode = window.CursorMode;

        if (IsCaptureMode(requestedMode) && !window.IsFocused)
        {
            captureSuspended = true;
            window.CursorMode = CursorMode.Normal;
        }
    }

    /// <summary>Gets or sets the game-requested cursor capture and visibility mode.</summary>
    internal CursorMode Mode
    {
        get => requestedMode;
        set => SetMode(value);
    }

    /// <summary>Gets whether pointer capture is actively engaged on the host window.</summary>
    internal bool IsCursorCaptured => IsCaptureMode(requestedMode) && window.IsFocused && !captureSuspended;

    /// <summary>Gets whether pointer capture is requested but deferred pending focus and explicit user input.</summary>
    internal bool IsCaptureSuspended => IsCaptureMode(requestedMode) && (!window.IsFocused || captureSuspended);

    /// <summary>Releases active pointer capture on focus loss and keeps capture deferred when focus returns.</summary>
    internal void OnFocusChanged(bool focused)
    {
        if (focused)
            return;

        absorbedButtonsMask = 0;

        if (!IsCaptureMode(requestedMode))
            return;

        var wasActive = !captureSuspended;
        captureSuspended = true;
        ApplyHostMode(CursorMode.Normal);

        if (wasActive)
            onCaptureChanged();
    }

    /// <summary>Re-engages deferred pointer capture on a client-area mouse press and absorbs that click.</summary>
    internal bool TryConsumeMouseDown(MouseButton button)
    {
        if (!captureSuspended || !window.IsFocused || !IsCaptureMode(requestedMode))
            return false;

        var bit = ButtonBit(button);

        if (bit != 0)
            absorbedButtonsMask |= bit;

        EngageCapture();
        return true;
    }

    /// <summary>Suppresses the matching release for a mouse button press absorbed during pointer recapture.</summary>
    internal bool TryConsumeMouseUp(MouseButton button)
    {
        var bit = ButtonBit(button);

        if (bit == 0 || (absorbedButtonsMask & bit) == 0)
            return false;

        absorbedButtonsMask &= ~bit;
        return true;
    }

    /// <summary>Re-engages deferred pointer capture on an active non-system key press while focused.</summary>
    internal void OnKeyDown(WindowKeyEvent e, KeyModifiers activeModifiers)
    {
        if (!captureSuspended || !window.IsFocused || !IsCaptureMode(requestedMode))
            return;

        if (!IsRecaptureKey(e, activeModifiers))
            return;

        EngageCapture();
    }

    /// <summary>Clears transient absorbed mouse-button tracking during an input reset.</summary>
    internal void ResetTransient() => absorbedButtonsMask = 0;

    private void SetMode(CursorMode value)
    {
        if (!Enum.IsDefined(value))
            throw new ArgumentOutOfRangeException(nameof(value), value, "Cursor mode must be a defined value.");

        var wasCapture = IsCaptureMode(requestedMode);
        var wasActive = IsCursorCaptured;
        requestedMode = value;

        if (!IsCaptureMode(value))
        {
            captureSuspended = false;
            ApplyHostMode(value);

            if (wasActive)
                onCaptureChanged();

            return;
        }

        if (!window.IsFocused)
        {
            captureSuspended = true;
            ApplyHostMode(CursorMode.Normal);

            if (wasActive)
                onCaptureChanged();

            return;
        }

        if (!wasCapture)
            captureSuspended = false;

        ApplyHostMode(captureSuspended ? CursorMode.Normal : value);

        if (!wasActive && IsCursorCaptured)
            onCaptureChanged();
    }

    private void EngageCapture()
    {
        captureSuspended = false;
        ApplyHostMode(requestedMode);
        onCaptureChanged();
    }

    private void ApplyHostMode(CursorMode effective)
    {
        if (window.CursorMode != effective)
            window.CursorMode = effective;
    }

    private static bool IsCaptureMode(CursorMode mode) => mode is CursorMode.Disabled or CursorMode.Captured;

    private static uint ButtonBit(MouseButton button)
    {
        var index = (int)button;
        return (uint)index < 32u ? 1u << index : 0u;
    }

    private static bool IsRecaptureKey(WindowKeyEvent e, KeyModifiers activeModifiers)
    {
        if (e.IsRepeat || ((e.Modifiers | activeModifiers) & NonRecaptureModifiers) != 0)
            return false;

        return e.Key switch
        {
            Keys.Unknown or Keys.Escape or Keys.Tab or Keys.GraveAccent => false,
            Keys.CapsLock or Keys.ScrollLock or Keys.NumLock or Keys.PrintScreen or Keys.Pause or Keys.Menu => false,
            >= Keys.F1 and <= Keys.F12 => false,
            >= Keys.LeftShift and <= Keys.RightSuper => false,
            _ => true
        };
    }
}
