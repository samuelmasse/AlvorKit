namespace AlvorKit;

/// <summary>One RGBA8 window icon candidate image arranged left-to-right, top-to-bottom.</summary>
/// <param name="Size">Image width and height in pixels.</param>
/// <param name="Pixels">Top-down RGBA8 pixels of length <c>Size.X * Size.Y</c>.</param>
public readonly record struct WindowIconImage(Vec2u Size, ReadOnlyMemory<Vec4u8> Pixels);
