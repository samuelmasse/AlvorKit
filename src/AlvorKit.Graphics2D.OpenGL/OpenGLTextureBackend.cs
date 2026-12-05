namespace AlvorKit;

/// <summary>OpenGL texture resource backing an API-agnostic <see cref="Texture"/> across 2D and multi-target bindings.</summary>
public class OpenGLTextureBackend : ITextureBackend
{
    private readonly GlLayer gl;
    private readonly Vec2u size;
    private readonly GlTextureTarget target;
    private readonly TextureOrigin origin;
    private GlTextureHandle id;

    /// <summary>Gets the tracked OpenGL texture handle.</summary>
    public GlTextureHandle Id => id;

    /// <summary>Gets the OpenGL texture target bound by this resource.</summary>
    public GlTextureTarget Target => target;

    /// <inheritdoc />
    public Vec2u Size => size;

    /// <inheritdoc />
    public TextureOrigin Origin => origin;

    /// <summary>Allocates an empty RGBA8 OpenGL 2D texture of the requested pixel dimensions with top-left row storage.</summary>
    public OpenGLTextureBackend(GlLayer gl, Vec2u size)
        : this(gl, size, GlTextureTarget.Texture2D, TextureOrigin.TopLeft) { }

    /// <summary>Allocates an empty RGBA8 OpenGL 2D texture with the requested pixel dimensions and vertical storage origin.</summary>
    public OpenGLTextureBackend(GlLayer gl, Vec2u size, TextureOrigin origin)
        : this(gl, size, GlTextureTarget.Texture2D, origin) { }

    /// <summary>Allocates an OpenGL texture handle for the requested target with top-left vertical storage origin.</summary>
    public OpenGLTextureBackend(GlLayer gl, Vec2u size, GlTextureTarget target)
        : this(gl, size, target, TextureOrigin.TopLeft) { }

    /// <summary>Allocates an OpenGL texture handle for the requested target and origin, creating RGBA8 storage for 2D targets.</summary>
    public OpenGLTextureBackend(GlLayer gl, Vec2u size, GlTextureTarget target, TextureOrigin origin)
    {
        this.gl = gl;
        this.size = size;
        this.target = target;
        this.origin = origin;
        id = gl.GenTexture();

        if (target != GlTextureTarget.Texture2D)
            return;

        ReadOnlySpan<byte> empty = [];
        gl.ActiveTexture(GlTextureUnit.Texture0);
        gl.BindTexture(target, id);
        gl.TexImage2D(
            target,
            0,
            GlInternalFormat.Rgba8,
            size,
            0,
            GlPixelFormat.Rgba,
            GlPixelType.UnsignedByte,
            empty);
        gl.UnbindTexture(target);
        gl.ResetActiveTexture();
    }

    /// <inheritdoc />
    public void SetSampling(TextureFilter minFilter, TextureFilter magFilter, TextureWrap wrapS, TextureWrap wrapT)
    {
        gl.ActiveTexture(GlTextureUnit.Texture0);
        gl.BindTexture(target, id);
        gl.TexParameteri(target, GlTextureParameterName.TextureMinFilter, (int)ToMinFilter(minFilter));
        gl.TexParameteri(target, GlTextureParameterName.TextureMagFilter, (int)ToMagFilter(magFilter));
        gl.TexParameteri(target, GlTextureParameterName.TextureWrapS, (int)ToWrap(wrapS));
        gl.TexParameteri(target, GlTextureParameterName.TextureWrapT, (int)ToWrap(wrapT));
        gl.UnbindTexture(target);
        gl.ResetActiveTexture();
    }

    /// <inheritdoc />
    public void Upload(ReadOnlySpan<byte> rgbaBytes, bool generateMipmaps)
    {
        Require2DTarget();
        gl.ActiveTexture(GlTextureUnit.Texture0);
        gl.BindTexture(target, id);
        gl.PixelStorei(GlPixelStoreParameter.UnpackAlignment, 1);
        gl.TexImage2D(
            target,
            0,
            GlInternalFormat.Rgba8,
            size,
            0,
            GlPixelFormat.Rgba,
            GlPixelType.UnsignedByte,
            rgbaBytes);
        gl.ResetPixelStore(GlPixelStoreParameter.UnpackAlignment);

        if (generateMipmaps)
            gl.GenerateMipmap(target);

        gl.UnbindTexture(target);
        gl.ResetActiveTexture();
    }

    /// <inheritdoc />
    public void UploadRegion(Vec2u origin, Vec2u regionSize, ReadOnlySpan<byte> rgbaBytes)
    {
        Require2DTarget();

        if (regionSize.X == 0 || regionSize.Y == 0)
            return;

        gl.ActiveTexture(GlTextureUnit.Texture0);
        gl.BindTexture(target, id);
        gl.PixelStorei(GlPixelStoreParameter.UnpackAlignment, 1);
        gl.TexSubImage2D(
            target,
            0,
            (Vec2i)origin,
            regionSize,
            GlPixelFormat.Rgba,
            GlPixelType.UnsignedByte,
            rgbaBytes);
        gl.ResetPixelStore(GlPixelStoreParameter.UnpackAlignment);
        gl.UnbindTexture(target);
        gl.ResetActiveTexture();
    }

    /// <summary>Binds this OpenGL texture to the requested texture unit.</summary>
    public void Bind(GlTextureUnit unit)
    {
        gl.ActiveTexture(unit);
        gl.BindTexture(target, id);
        gl.ResetActiveTexture();
    }

    /// <summary>Unbinds this OpenGL texture from the requested texture unit.</summary>
    public void Unbind(GlTextureUnit unit)
    {
        gl.ActiveTexture(unit);
        gl.UnbindTexture(target);
        gl.ResetActiveTexture();
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (id == default)
            return;

        var handle = id;
        id = default;
        gl.DeleteTexture(handle);
    }

    private void Require2DTarget()
    {
        if (target != GlTextureTarget.Texture2D)
            throw new NotSupportedException($"Direct RGBA8 2D upload is unsupported for target {target}.");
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
