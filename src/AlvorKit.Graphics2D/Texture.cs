namespace AlvorKit;

/// <summary>Owns an API-agnostic two-dimensional RGBA8 texture backed by an <see cref="IGraphics2DBackend"/>.</summary>
public class Texture : IDisposable
{
    private readonly ITextureBackend backend;
    private TextureFilter minFilter = TextureFilter.Linear;
    private TextureFilter magFilter = TextureFilter.Linear;
    private TextureWrap wrapS = TextureWrap.ClampToEdge;
    private TextureWrap wrapT = TextureWrap.ClampToEdge;

    /// <summary>Gets the backend texture handle owned by this instance.</summary>
    public ITextureBackend Backend => backend;

    /// <summary>Gets the logical pixel dimensions of this texture.</summary>
    public Vec2u Size => backend.Size;

    /// <summary>Gets the vertical storage origin of this texture's rows.</summary>
    public TextureOrigin Origin => backend.Origin;

    /// <summary>Gets or sets the minification filter mode.</summary>
    public TextureFilter MinFilter
    {
        get => minFilter;
        set
        {
            minFilter = value;
            ApplySampling();
        }
    }

    /// <summary>Gets or sets the magnification filter mode.</summary>
    public TextureFilter MagFilter
    {
        get => magFilter;
        set
        {
            magFilter = value;
            ApplySampling();
        }
    }

    /// <summary>Gets or sets the horizontal coordinate wrap mode.</summary>
    public TextureWrap WrapS
    {
        get => wrapS;
        set
        {
            wrapS = value;
            ApplySampling();
        }
    }

    /// <summary>Gets or sets the vertical coordinate wrap mode.</summary>
    public TextureWrap WrapT
    {
        get => wrapT;
        set
        {
            wrapT = value;
            ApplySampling();
        }
    }

    /// <summary>Creates an empty texture from an existing backend texture resource.</summary>
    public Texture(ITextureBackend backend)
    {
        this.backend = backend;
        ApplySampling();
    }

    /// <summary>Creates an empty RGBA8 texture using the supplied graphics backend.</summary>
    public Texture(IGraphics2DBackend graphics, Vec2u size) : this(graphics.CreateTexture(size)) { }

    /// <summary>Uploads tightly packed top-down RGBA8 pixels into a sub-rectangle of level zero.</summary>
    public void UploadRegion(Vec2u origin, Vec2u size, ReadOnlySpan<Vec4u8> pixels) =>
        UploadRegion(origin, size, MemoryMarshal.AsBytes(pixels));

    /// <summary>Uploads tightly packed top-down RGBA8 pixel bytes into a sub-rectangle of level zero.</summary>
    public void UploadRegion(Vec2u origin, Vec2u size, ReadOnlySpan<byte> rgbaBytes)
    {
        var expectedBytes = (long)size.X * size.Y * 4L;

        if (rgbaBytes.Length != expectedBytes)
            throw new ArgumentException("Pixel byte count does not match the upload region size.", nameof(rgbaBytes));

        backend.UploadRegion(origin, size, rgbaBytes);
    }

    /// <summary>Releases the backend texture resource.</summary>
    public void Dispose() => backend.Dispose();

    private void ApplySampling() => backend.SetSampling(minFilter, magFilter, wrapS, wrapT);
}
