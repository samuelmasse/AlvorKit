namespace AlvorKit;

/// <summary>Persisted window mode, target monitor hint, and optional normalized work-area bounds.</summary>
/// <param name="Mode">Saved display mode: Normal, Maximized, or Fullscreen.</param>
/// <param name="Monitor">Display name reported by GLFW for the target monitor, or empty when unavailable.</param>
/// <param name="MonitorIndex">Zero-based monitor index used to disambiguate identical display names, or -1.</param>
/// <param name="Position">Normalized outer-frame top-left offset in monitor work area when Normal, else null.</param>
/// <param name="Size">Normalized outer-frame size in monitor work area when Normal, else null.</param>
public record WindowPlacement(
    WindowState Mode,
    string Monitor,
    int MonitorIndex,
    Vec2? Position,
    Vec2? Size);
