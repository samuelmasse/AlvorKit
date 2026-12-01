namespace AlvorKit;

/// <summary>OpenGL texture resource backing an API-agnostic <see cref="Texture"/>.</summary>
public class OpenGLTextureBackend : ITextureBackend
{
    private readonly GlLayer gl;
    private readonly GlTextureHandle id;
    private readonly Vec2u size;
    private readonly TextureOrigin origin;
    private bool disposed;

    /// <summary>Gets the tracked OpenGL texture handle.</summary>
    public GlTextureHandle Id => id;

    /// <inheritdoc />
    public Vec2u Size => size;

    /// <inheritdoc />
    public TextureOrigin Origin => origin;

    /// <summary>Allocates an empty RGBA8 OpenGL 2D texture of the requested pixel dimensions with top-left row storage.</summary>
    public OpenGLTextureBackend(GlLayer gl, Vec2u size) : this(gl, size, TextureOrigin.TopLeft) { }

    /// <summary>Allocates an empty RGBA8 OpenGL 2D texture with the requested pixel dimensions and vertical storage origin.</summary>
    public OpenGLTextureBackend(GlLayer gl, Vec2u size, TextureOrigin origin)
    {
        this.gl = gl;
        this.size = size;
        this.origin = origin;
        id = gl.GenTexture();

        ReadOnlySpan<byte> empty = [];
        gl.ActiveTexture(GlTextureUnit.Texture0);
        gl.BindTexture(GlTextureTarget.Texture2D, id);
        gl.TexImage2D(
            GlTextureTarget.Texture2D,
            0,
            GlInternalFormat.Rgba8,
            size,
            0,
            GlPixelFormat.Rgba,
            GlPixelType.UnsignedByte,
            empty);
        gl.UnbindTexture(GlTextureTarget.Texture2D);
        gl.ResetActiveTexture();
    }

    /// <inheritdoc />
    public void SetSampling(TextureFilter minFilter, TextureFilter magFilter, TextureWrap wrapS, TextureWrap wrapT)
    {
        gl.ActiveTexture(GlTextureUnit.Texture0);
        gl.BindTexture(GlTextureTarget.Texture2D, id);
        gl.TexParameteri(GlTextureTarget.Texture2D, GlTextureParameterName.TextureMinFilter, (int)ToMinFilter(minFilter));
        gl.TexParameteri(GlTextureTarget.Texture2D, GlTextureParameterName.TextureMagFilter, (int)ToMagFilter(magFilter));
        gl.TexParameteri(GlTextureTarget.Texture2D, GlTextureParameterName.TextureWrapS, (int)ToWrap(wrapS));
        gl.TexParameteri(GlTextureTarget.Texture2D, GlTextureParameterName.TextureWrapT, (int)ToWrap(wrapT));
        gl.UnbindTexture(GlTextureTarget.Texture2D);
        gl.ResetActiveTexture();
    }

    /// <inheritdoc />
    public void Upload(ReadOnlySpan<byte> rgbaBytes, bool generateMipmaps)
    {
        gl.ActiveTexture(GlTextureUnit.Texture0);
        gl.BindTexture(GlTextureTarget.Texture2D, id);
        gl.PixelStorei(GlPixelStoreParameter.UnpackAlignment, 1);
        gl.TexImage2D(
            GlTextureTarget.Texture2D,
            0,
            GlInternalFormat.Rgba8,
            size,
            0,
            GlPixelFormat.Rgba,
            GlPixelType.UnsignedByte,
            rgbaBytes);
        gl.ResetPixelStore(GlPixelStoreParameter.UnpackAlignment);

        if (generateMipmaps)
            gl.GenerateMipmap(GlTextureTarget.Texture2D);

        gl.UnbindTexture(GlTextureTarget.Texture2D);
        gl.ResetActiveTexture();
    }

    /// <inheritdoc />
    public void UploadRegion(Vec2u origin, Vec2u regionSize, ReadOnlySpan<byte> rgbaBytes)
    {
        if (regionSize.X == 0 || regionSize.Y == 0)
            return;

        gl.ActiveTexture(GlTextureUnit.Texture0);
        gl.BindTexture(GlTextureTarget.Texture2D, id);
        gl.PixelStorei(GlPixelStoreParameter.UnpackAlignment, 1);
        gl.TexSubImage2D(
            GlTextureTarget.Texture2D,
            0,
            (Vec2i)origin,
            regionSize,
            GlPixelFormat.Rgba,
            GlPixelType.UnsignedByte,
            rgbaBytes);
        gl.ResetPixelStore(GlPixelStoreParameter.UnpackAlignment);
        gl.UnbindTexture(GlTextureTarget.Texture2D);
        gl.ResetActiveTexture();
    }

    /// <summary>Binds this OpenGL texture to the requested texture unit.</summary>
    public void Bind(GlTextureUnit unit)
    {
        gl.ActiveTexture(unit);
        gl.BindTexture(GlTextureTarget.Texture2D, id);
        gl.ResetActiveTexture();
    }

    /// <summary>Unbinds this OpenGL texture from the requested texture unit.</summary>
    public void Unbind(GlTextureUnit unit)
    {
        gl.ActiveTexture(unit);
        gl.UnbindTexture(GlTextureTarget.Texture2D);
        gl.ResetActiveTexture();
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (disposed)
            return;

        disposed = true;
        gl.DeleteTexture(id);
    }

    private static GlTextureMinFilter ToMinFilter(TextureFilter filter) => filter switch
    {
        TextureFilter.Nearest => GlTextureMinFilter.Nearest,
        TextureFilter.Linear => GlTextureMinFilter.Linear,
        TextureFilter.NearestMipmapNearest => GlTextureMinFilter.NearestMipmapNearest,
        TextureFilter.LinearMipmapNearest => GlTextureMinFilter.LinearMipmapNearest,
        TextureFilter.NearestMipmapLinear => GlTextureMinFilter.NearestMipmapLinear,
        TextureFilter.LinearMipmapLinear => GlTextureMinFilter.LinearMipmapLinear,
        _ => throw new ArgumentOutOfRangeException(nameof(filter), filter, null)
    };

    private static GlTextureMagFilter ToMagFilter(TextureFilter filter) => filter switch
    {
        TextureFilter.Nearest => GlTextureMagFilter.Nearest,
        TextureFilter.NearestMipmapNearest => GlTextureMagFilter.Nearest,
        TextureFilter.NearestMipmapLinear => GlTextureMagFilter.Nearest,
        TextureFilter.Linear => GlTextureMagFilter.Linear,
        TextureFilter.LinearMipmapNearest => GlTextureMagFilter.Linear,
        TextureFilter.LinearMipmapLinear => GlTextureMagFilter.Linear,
        _ => throw new ArgumentOutOfRangeException(nameof(filter), filter, null)
    };

    private static GlTextureWrapMode ToWrap(TextureWrap wrap) => wrap switch
    {
        TextureWrap.ClampToEdge => GlTextureWrapMode.ClampToEdge,
        TextureWrap.Repeat => GlTextureWrapMode.Repeat,
        TextureWrap.MirroredRepeat => GlTextureWrapMode.MirroredRepeat,
        _ => throw new ArgumentOutOfRangeException(nameof(wrap), wrap, null)
    };
}
