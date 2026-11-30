namespace AlvorKit;

/// <summary>Owns a two-dimensional RGBA8 texture and uploads top-down pixel spans into level zero.</summary>
public class Texture2D : Texture
{
    /// <summary>Creates a two-dimensional texture using the supplied graphics backend.</summary>
    public Texture2D(IGraphics2DBackend graphics, Vec2u size) : base(graphics, size) { }

    /// <summary>Creates a two-dimensional texture wrapping an existing backend texture.</summary>
    public Texture2D(ITextureBackend backend) : base(backend) { }

    /// <summary>Uploads top-down RGBA8 pixels into texture level zero.</summary>
    public ReadOnlySpan<Vec4u8> Pixels { set => SetPixels(value); }

    /// <summary>Uploads top-down RGBA8 pixels into texture level zero and generates mipmaps.</summary>
    public ReadOnlySpan<Vec4u8> PixelsMipmap { set => SetPixelsMipmap(value); }

    /// <summary>Uploads unmanaged top-down pixel data into level zero as tightly packed RGBA8 bytes.</summary>
    public void SetPixels<T>(ReadOnlySpan<T> pixels) where T : unmanaged => UploadPixels(pixels, false);

    /// <summary>Uploads unmanaged top-down pixel data into level zero and generates mipmaps.</summary>
    public void SetPixelsMipmap<T>(ReadOnlySpan<T> pixels) where T : unmanaged => UploadPixels(pixels, true);

    private void UploadPixels<T>(ReadOnlySpan<T> pixels, bool generateMipmaps) where T : unmanaged
    {
        const int bytesPerPixel = 4;

        var pixelBytes = MemoryMarshal.AsBytes(pixels);
        var expectedBytes = (long)Size.X * Size.Y * bytesPerPixel;

        if (pixelBytes.Length != expectedBytes)
            throw new ArgumentException("Pixel byte count does not match the texture size.", nameof(pixels));

        Backend.Upload(pixelBytes, generateMipmaps);
    }
}
