namespace AlvorKit;

/// <summary>Backend-owned two-dimensional RGBA8 texture resource consumed by <see cref="Texture"/>.</summary>
public interface ITextureBackend : IDisposable
{
    /// <summary>Gets the logical pixel dimensions of this texture.</summary>
    Vec2u Size { get; }

    /// <summary>Gets the vertical storage origin of this texture's rows.</summary>
    TextureOrigin Origin { get; }

    /// <summary>Updates the sampling filter and coordinate wrap modes for this texture.</summary>
    void SetSampling(TextureFilter minFilter, TextureFilter magFilter, TextureWrap wrapS, TextureWrap wrapT);

    /// <summary>Uploads tightly packed top-down RGBA8 pixel bytes into level zero.</summary>
    void Upload(ReadOnlySpan<byte> rgbaBytes, bool generateMipmaps);

    /// <summary>Uploads tightly packed top-down RGBA8 pixel bytes into a top-left-origin sub-rectangle of level zero.</summary>
    void UploadRegion(Vec2u origin, Vec2u size, ReadOnlySpan<byte> rgbaBytes);
}
