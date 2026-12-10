namespace AlvorKit;

/// <summary>Work-area geometry and identity snapshot for one connected display.</summary>
/// <param name="Name">Monitor name reported by GLFW, or empty when unavailable.</param>
/// <param name="Index">Zero-based index in the active monitor list.</param>
/// <param name="WorkPosition">Top-left desktop coordinate of the monitor's usable work area.</param>
/// <param name="WorkSize">Width and height of the monitor's usable work area.</param>
internal readonly record struct WindowMonitorArea(string Name, int Index, Vec2i WorkPosition, Vec2i WorkSize);
