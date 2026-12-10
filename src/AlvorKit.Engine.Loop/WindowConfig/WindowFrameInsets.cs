namespace AlvorKit;

/// <summary>Window decoration frame thicknesses in GLFW screen coordinates.</summary>
/// <param name="Left">Left border thickness.</param>
/// <param name="Top">Top titlebar and border thickness.</param>
/// <param name="Right">Right border thickness.</param>
/// <param name="Bottom">Bottom border thickness.</param>
internal readonly record struct WindowFrameInsets(int Left, int Top, int Right, int Bottom)
{
    /// <summary>Gets the combined horizontal border thickness.</summary>
    internal int Horizontal => Left + Right;

    /// <summary>Gets the combined vertical titlebar and border thickness.</summary>
    internal int Vertical => Top + Bottom;
}
