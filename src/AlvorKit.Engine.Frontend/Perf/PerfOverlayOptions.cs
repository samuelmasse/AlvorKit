namespace AlvorKit;

/// <summary>Configuration options for the prebuilt engine performance overlay.</summary>
public class PerfOverlayOptions
{
    /// <summary>Context name under which the overlay cycle action is registered.</summary>
    public const string ActionContext = "Engine";

    /// <summary>Action name for cycling performance overlay density modes.</summary>
    public const string ActionName = "PerfOverlay";

    /// <summary>Canonical action identifier for cycling the performance overlay.</summary>
    public static readonly InputActionId ActionId = new(ActionContext, ActionName);

    private InputBinding[] cycleBindings = [InputBinding.Key(Keys.F3)];
    private PerfOverlayMode initialMode = PerfOverlayMode.Off;
    private PerfOverlayCorner corner = PerfOverlayCorner.TopRight;
    private Vec2 margin = new(10f, 10f);
    private PerfOverlayTheme theme = PerfOverlayTheme.Slate;
    private bool autoScaleGraph = true;
    private bool showWindowControls = true;

    /// <summary>Gets or sets the default bindings registered for <c>Engine.PerfOverlay</c> (empty leaves it unbound by default).</summary>
    public InputBinding[] CycleBindings { get => cycleBindings; set => cycleBindings = value ?? []; }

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
}
