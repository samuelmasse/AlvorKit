namespace AlvorKit;

/// <summary>OpenGL interop helpers for binding and inspecting <see cref="Texture"/> handles.</summary>
public static class OpenGLTextureExtensions
{
    /// <summary>Returns the underlying OpenGL texture handle owned by <paramref name="texture"/>.</summary>
    public static GlTextureHandle GetGlHandle(this Texture texture) => RequireBackend(texture).Id;

    /// <summary>Returns the OpenGL texture target bound by <paramref name="texture"/>.</summary>
    public static GlTextureTarget GetGlTarget(this Texture texture) => RequireBackend(texture).Target;

    /// <summary>Binds an OpenGL-backed texture to the requested texture unit.</summary>
    public static void Bind(this Texture texture, GlTextureUnit unit) => RequireBackend(texture).Bind(unit);

    /// <summary>Binds an OpenGL-backed texture to texture unit zero.</summary>
    public static void Bind(this Texture texture) => RequireBackend(texture).Bind(GlTextureUnit.Texture0);

    /// <summary>Unbinds an OpenGL-backed texture from the requested texture unit.</summary>
    public static void Unbind(this Texture texture, GlTextureUnit unit) => RequireBackend(texture).Unbind(unit);

    /// <summary>Unbinds an OpenGL-backed texture from texture unit zero.</summary>
    public static void Unbind(this Texture texture) => RequireBackend(texture).Unbind(GlTextureUnit.Texture0);

    private static OpenGLTextureBackend RequireBackend(Texture texture) =>
        texture.Backend as OpenGLTextureBackend
        ?? throw new InvalidOperationException("Texture is not backed by OpenGL.");
}
