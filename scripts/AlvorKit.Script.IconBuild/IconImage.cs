namespace AlvorKit;

/// <summary>Top-down tightly packed RGBA8 icon image with width, height, and pixel bytes.</summary>
/// <param name="Width">Image width in pixels.</param>
/// <param name="Height">Image height in pixels.</param>
/// <param name="Rgba">Top-down tightly packed RGBA8 pixel buffer of length <c>Width * Height * 4</c>.</param>
internal readonly record struct IconImage(int Width, int Height, byte[] Rgba);
