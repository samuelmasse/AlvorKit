namespace AlvorKit;

/// <summary>Persisted window mode, target display, proportional bounds, synchronization, and frame-rate limits.</summary>
/// <param name="Mode">Saved display mode: Normal, Maximized, or Fullscreen (borderless).</param>
/// <param name="Monitor">Display name reported by GLFW for the target monitor, or empty when unavailable.</param>
/// <param name="MonitorIndex">Zero-based monitor index used to disambiguate identical display names, or -1.</param>
/// <param name="Position">Normalized outer-frame top-left offset in monitor work area when Normal, else null.</param>
/// <param name="Size">Normalized outer-frame size in monitor work area when Normal, else null.</param>
/// <param name="VSync">Preferred presentation synchronization mode.</param>
/// <param name="MaxFps">Foreground frame-rate cap in FPS (0 disables capping).</param>
/// <param name="BackgroundMaxFps">Unfocused background frame-rate cap in FPS (0 matches foreground).</param>
public record WindowConfig(
    WindowState Mode,
    string Monitor,
    int MonitorIndex,
    Vec2? Position,
    Vec2? Size,
    VSyncMode VSync,
    int MaxFps,
    int BackgroundMaxFps);
