namespace AlvorKit;

/// <summary>Sampling filter mode for two-dimensional textures.</summary>
public enum TextureFilter
{
    /// <summary>Point sampling without interpolation.</summary>
    Nearest,

    /// <summary>Bilinear interpolation within one mip level.</summary>
    Linear,

    /// <summary>Point sampling within the nearest mip level.</summary>
    NearestMipmapNearest,

    /// <summary>Bilinear interpolation within the nearest mip level.</summary>
    LinearMipmapNearest,

    /// <summary>Point sampling interpolated between two mip levels.</summary>
    NearestMipmapLinear,

    /// <summary>Trilinear interpolation across two mip levels.</summary>
    LinearMipmapLinear
}
