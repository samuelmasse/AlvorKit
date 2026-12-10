namespace AlvorKit;

/// <summary>Color palette used by the prebuilt engine performance overlay.</summary>
/// <param name="PanelBackground">Translucent panel fill color.</param>
/// <param name="PanelBorder">Outer panel border color.</param>
/// <param name="GraphBackground">Scrolling frame-time graph backdrop fill color.</param>
/// <param name="GraphBorder">Scrolling frame-time graph border color.</param>
/// <param name="PrimaryText">Primary telemetry row text color.</param>
/// <param name="SecondaryText">Secondary/muted telemetry row text color.</param>
/// <param name="CpuText">CPU timing row and graph accent color.</param>
/// <param name="GameText">Game-contributed telemetry row text color.</param>
/// <param name="Divider">Thin horizontal divider separating engine and game rows.</param>
public readonly record struct PerfOverlayTheme(
    Vec4 PanelBackground,
    Vec4 PanelBorder,
    Vec4 GraphBackground,
    Vec4 GraphBorder,
    Vec4 PrimaryText,
    Vec4 SecondaryText,
    Vec4 CpuText,
    Vec4 GameText,
    Vec4 Divider)
{
    /// <summary>Neutral dark slate engine theme suitable across dark and bright scenes.</summary>
    public static PerfOverlayTheme Slate => new(
        new(0.055f, 0.070f, 0.098f, 0.86f),
        new(0.45f, 0.54f, 0.68f, 0.45f),
        new(0.025f, 0.035f, 0.055f, 0.92f),
        new(0.32f, 0.40f, 0.54f, 0.45f),
        new(0.92f, 0.95f, 0.99f, 0.96f),
        new(0.72f, 0.80f, 0.90f, 0.90f),
        new(0.40f, 0.88f, 1.00f, 0.96f),
        new(0.84f, 0.90f, 0.98f, 0.92f),
        new(0.60f, 0.70f, 0.84f, 0.22f));

    /// <summary>Tactical cyan theme matching classic AlvorCE diagnostics styling.</summary>
    public static PerfOverlayTheme Cyan => new(
        new(0.016f, 0.036f, 0.072f, 0.84f),
        new(0.32f, 0.66f, 1.00f, 0.58f),
        new(0.008f, 0.018f, 0.040f, 0.92f),
        new(0.24f, 0.52f, 0.84f, 0.48f),
        new(0.86f, 0.95f, 1.00f, 0.96f),
        new(0.68f, 0.86f, 1.00f, 0.90f),
        new(0.46f, 0.88f, 1.00f, 0.96f),
        new(0.62f, 0.84f, 0.98f, 0.92f),
        new(0.32f, 0.66f, 1.00f, 0.28f));

    /// <summary>Dark crimson-accented theme tuned for warm or industrial palettes.</summary>
    public static PerfOverlayTheme Crimson => new(
        new(0.075f, 0.030f, 0.030f, 0.86f),
        new(0.84f, 0.28f, 0.22f, 0.58f),
        new(0.038f, 0.014f, 0.014f, 0.92f),
        new(0.64f, 0.22f, 0.18f, 0.48f),
        new(0.98f, 0.93f, 0.92f, 0.96f),
        new(0.86f, 0.74f, 0.72f, 0.90f),
        new(0.42f, 0.88f, 1.00f, 0.96f),
        new(0.96f, 0.82f, 0.62f, 0.94f),
        new(0.84f, 0.28f, 0.22f, 0.28f));
}
