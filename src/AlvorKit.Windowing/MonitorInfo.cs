namespace AlvorKit;

/// <summary>Describes a connected desktop display exposed by the active window host.</summary>
/// <param name="Name">Display name reported by the platform windowing backend.</param>
/// <param name="Index">Zero-based index in the active monitor list.</param>
/// <param name="Position">Top-left virtual desktop coordinate of the display.</param>
/// <param name="Size">Native full display dimensions in screen coordinates.</param>
/// <param name="RefreshRate">Current refresh rate in Hertz, or 0 when unavailable.</param>
/// <param name="IsPrimary">Whether this display is the operating system primary monitor.</param>
public readonly record struct MonitorInfo(
    string Name,
    int Index,
    Vec2i Position,
    Vec2i Size,
    int RefreshRate,
    bool IsPrimary);
