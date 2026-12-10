namespace AlvorKit;

/// <summary>Configuration options for the prebuilt engine performance overlay.</summary>
public class PerfOverlayOptions
{
    private Keys cycleKey = Keys.F3;
    private bool requireShift;
    private bool requireControl;
    private bool requireAlt;
    private PerfOverlayMode initialMode = PerfOverlayMode.Off;
    private PerfOverlayCorner corner = PerfOverlayCorner.TopRight;
    private Vec2 margin = new(10f, 10f);
    private PerfOverlayTheme theme = PerfOverlayTheme.Slate;
    private bool autoScaleGraph = true;
    private bool showWindowControls = true;
    private string hotkeyLabel = "F3";

    /// <summary>Gets or sets the key that cycles overlay density (<see cref="PerfOverlayMode"/>).</summary>
    public Keys CycleKey { get => cycleKey; set => cycleKey = value; }

    /// <summary>Gets or sets whether Shift must be held when pressing <see cref="CycleKey"/>.</summary>
    public bool RequireShift { get => requireShift; set => requireShift = value; }

    /// <summary>Gets or sets whether Control must be held when pressing <see cref="CycleKey"/>.</summary>
    public bool RequireControl { get => requireControl; set => requireControl = value; }

    /// <summary>Gets or sets whether Alt must be held when pressing <see cref="CycleKey"/>.</summary>
    public bool RequireAlt { get => requireAlt; set => requireAlt = value; }

    /// <summary>Gets or sets the initial overlay visibility mode at startup.</summary>
    public PerfOverlayMode InitialMode { get => initialMode; set => initialMode = value; }

    /// <summary>Gets or sets the window corner where the overlay anchors.</summary>
    public PerfOverlayCorner Corner { get => corner; set => corner = value; }

    /// <summary>Gets or sets the inset margin in logical UI units from the anchored corner.</summary>
    public Vec2 Margin { get => margin; set => margin = value; }

    /// <summary>Gets or sets the color palette applied to the overlay chrome and text.</summary>
    public PerfOverlayTheme Theme { get => theme; set => theme = value; }

    /// <summary>Gets or sets whether the frame-time graph Y-axis auto-scales to recent frame times.</summary>
    public bool AutoScaleGraph { get => autoScaleGraph; set => autoScaleGraph = value; }

    /// <summary>Gets or sets whether the compact overlay includes interactive display, VSync, and FPS cap controls.</summary>
    public bool ShowWindowControls { get => showWindowControls; set => showWindowControls = value; }

    /// <summary>Gets or sets the compact key label shown in the overlay header badge.</summary>
    public string HotkeyLabel { get => hotkeyLabel; set => hotkeyLabel = value ?? ""; }
}
