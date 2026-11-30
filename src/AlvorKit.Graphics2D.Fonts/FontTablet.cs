namespace AlvorKit;

/// <summary>Owns one square glyph atlas texture.</summary>
internal class FontTablet : IDisposable
{
    /// <summary>The square atlas edge length in pixels.</summary>
    internal const int DefaultSize = 2048;

    private readonly Texture texture;
    private TextureFilter magFilter;

    /// <summary>Gets the square atlas edge length in pixels.</summary>
    internal int Size => DefaultSize;

    /// <summary>Gets the atlas texture.</summary>
    internal Texture Texture => texture;

    /// <summary>Gets the magnification filter configured for this tablet.</summary>
    internal TextureFilter MagFilter => magFilter;

    /// <summary>Creates an empty RGBA8 atlas texture.</summary>
    internal FontTablet(IGraphics2DBackend graphics, TextureFilter magFilter)
    {
        this.magFilter = magFilter;
        texture = new Texture(graphics, (DefaultSize, DefaultSize))
        {
            MinFilter = TextureFilter.Linear,
            MagFilter = magFilter,
            WrapS = TextureWrap.ClampToEdge,
            WrapT = TextureWrap.ClampToEdge
        };
    }

    /// <summary>Applies the owning font's magnification filter when a scratch tablet becomes its atlas.</summary>
    internal void SetMagFilter(TextureFilter value)
    {
        if (value == magFilter)
            return;

        texture.MagFilter = value;
        magFilter = value;
    }

    /// <summary>Deletes the atlas texture.</summary>
    public void Dispose() => texture.Dispose();
}
