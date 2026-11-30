namespace AlvorKit;

/// <summary>Coordinate wrapping mode for two-dimensional textures.</summary>
public enum TextureWrap
{
    /// <summary>Clamps out-of-range coordinates to the edge texels.</summary>
    ClampToEdge,

    /// <summary>Tiles the texture across integer boundaries.</summary>
    Repeat,

    /// <summary>Mirrors the texture on alternating tiles.</summary>
    MirroredRepeat
}
