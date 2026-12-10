namespace AlvorKit;

/// <summary>Client position and size in GLFW screen coordinates.</summary>
/// <param name="ClientPosition">Top-left client area coordinates in desktop screen space.</param>
/// <param name="ClientSize">Client area width and height in screen coordinates.</param>
internal readonly record struct WindowBounds(Vec2i ClientPosition, Vec2i ClientSize);
