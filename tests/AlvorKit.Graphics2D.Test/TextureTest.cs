namespace AlvorKit;

/// <summary>Tests texture ownership, pixel upload validation, and OpenGL backend interop.</summary>
[TestClass]
public class TextureTest
{
    /// <summary>Texture construction stores the backend handle and size.</summary>
    [TestMethod]
    public void Constructor_SetsProperties()
    {
        var (_, _, graphics) = Graphics2DTestHarness.CreateOpenGLBackend();
        using var texture = new Texture(graphics, (12u, 24u));

        Assert.AreNotEqual(default, texture.GetGlHandle());
        Assert.AreEqual(new Vec2u(12u, 24u), texture.Size);
        Assert.AreEqual(TextureOrigin.TopLeft, texture.Origin);
        graphics.Dispose();
    }

    /// <summary>OpenGL texture backends preserve explicit bottom-left render-target storage origin.</summary>
    [TestMethod]
    public void Constructor_WithBottomLeftOrigin_PreservesOrigin()
    {
        var (_, gl) = Graphics2DTestHarness.CreateLayer();
        using var texture = new Texture(new OpenGLTextureBackend(gl, (16u, 8u), TextureOrigin.BottomLeft));

        Assert.AreEqual(TextureOrigin.BottomLeft, texture.Origin);
    }

    /// <summary>Disposing an unbound texture deletes the tracked handle.</summary>
    [TestMethod]
    public void Dispose_WhenUnbound_DeletesTexture()
    {
        var (backend, _, graphics) = Graphics2DTestHarness.CreateOpenGLBackend();
        var texture = new Texture(graphics, (1u, 1u));
        var id = (uint)texture.GetGlHandle();

        texture.Dispose();

        CollectionAssert.Contains(backend.Deleted, id);
        graphics.Dispose();
    }

    /// <summary>Unbinding a texture that was never bound surfaces the layer's strict state error.</summary>
    [TestMethod]
    public void Unbind_WhenNotBound_Throws()
    {
        var (_, _, graphics) = Graphics2DTestHarness.CreateOpenGLBackend();
        using var texture = new Texture(graphics, (1u, 1u));

        Assert.Throws<GlNotBoundException>(() => texture.Unbind(GlTextureUnit.Texture0));
        graphics.Dispose();
    }

    /// <summary>Binding over an existing live binding surfaces the layer's strict state error.</summary>
    [TestMethod]
    public void Bind_WhenAlreadyBound_Throws()
    {
        var (_, _, graphics) = Graphics2DTestHarness.CreateOpenGLBackend();
        var texture = new Texture(graphics, (1u, 1u));

        texture.Bind(GlTextureUnit.Texture0);

        Assert.Throws<GlAlreadyBoundException>(() => texture.Bind(GlTextureUnit.Texture0));
    }

    /// <summary>A matched bind and unbind pair leaves strict layer state clean.</summary>
    [TestMethod]
    public void BindAndUnbind_Succeeds()
    {
        var (_, _, graphics) = Graphics2DTestHarness.CreateOpenGLBackend();
        using var texture = new Texture(graphics, (1u, 1u));

        texture.Bind(GlTextureUnit.Texture0);
        texture.Unbind(GlTextureUnit.Texture0);
        graphics.Dispose();
    }

    /// <summary>Texture2D supports repeated level-zero pixel uploads.</summary>
    [TestMethod]
    public void SetPixels_MultipleTimes_UploadsBothSpans()
    {
        var (backend, _, graphics) = Graphics2DTestHarness.CreateOpenGLBackend();
        using var texture = new Texture2D(graphics, (1u, 1u));
        var callsBefore = backend.TexImage2DCalls;
        Vec4u8[] first = [(1, 2, 3, 4)];
        Vec4u8[] second = [(5, 6, 7, 8)];

        texture.Pixels = first;
        texture.Pixels = second;

        Assert.AreEqual(callsBefore + 2, backend.TexImage2DCalls);
        Assert.AreEqual(GlInternalFormat.Rgba8, backend.LastTexImage2DInternalFormat);
        graphics.Dispose();
    }

    /// <summary>Generic byte uploads succeed when the span contains exactly one RGBA8 value per texture pixel.</summary>
    [TestMethod]
    public void SetPixels_WithExactByteCount_UploadsPixels()
    {
        var (backend, _, graphics) = Graphics2DTestHarness.CreateOpenGLBackend();
        using var texture = new Texture2D(graphics, (2u, 1u));
        var callsBefore = backend.TexImage2DCalls;
        byte[] pixels = [1, 2, 3, 4, 5, 6, 7, 8];

        texture.SetPixels<byte>(pixels);

        Assert.AreEqual(callsBefore + 1, backend.TexImage2DCalls);
        Assert.AreEqual(GlInternalFormat.Rgba8, backend.LastTexImage2DInternalFormat);
        graphics.Dispose();
    }

    /// <summary>Pixel uploads reject spans whose byte count does not match the texture size.</summary>
    [TestMethod]
    public void SetPixels_WithWrongByteCount_ThrowsBeforeUpload()
    {
        var (backend, _, graphics) = Graphics2DTestHarness.CreateOpenGLBackend();
        using var texture = new Texture2D(graphics, (2u, 1u));
        var callsBefore = backend.TexImage2DCalls;
        Vec4u8[] pixels = [(1, 2, 3, 4)];

        var exception = Assert.ThrowsException<ArgumentException>(() =>
        {
            texture.Pixels = pixels;
        });

        Assert.AreEqual("pixels", exception.ParamName);
        Assert.AreEqual(callsBefore, backend.TexImage2DCalls);
        graphics.Dispose();
    }

    /// <summary>PixelsMipmap uploads pixels and then regenerates texture mipmaps.</summary>
    [TestMethod]
    public void SetPixelsMipmap_UploadsAndGeneratesMipmap()
    {
        var (backend, _, graphics) = Graphics2DTestHarness.CreateOpenGLBackend();
        using var texture = new Texture2D(graphics, (1u, 1u));
        var callsBefore = backend.TexImage2DCalls;
        Vec4u8[] pixels = [(0xFF, 0xFF, 0xFF, 0xFF)];

        texture.PixelsMipmap = pixels;

        Assert.AreEqual(callsBefore + 1, backend.TexImage2DCalls);
        Assert.AreEqual(GlInternalFormat.Rgba8, backend.LastTexImage2DInternalFormat);
        Assert.AreEqual(1, backend.GenerateMipmapCalls);
        graphics.Dispose();
    }

    /// <summary>Texture parameter convenience properties update sampling state.</summary>
    [TestMethod]
    public void FilterAndWrapProperties_SetTextureParameters()
    {
        var (backend, _, graphics) = Graphics2DTestHarness.CreateOpenGLBackend();
        using var texture = new Texture(graphics, (1u, 1u))
        {
            MinFilter = TextureFilter.LinearMipmapLinear,
            MagFilter = TextureFilter.Linear,
            WrapS = TextureWrap.Repeat,
            WrapT = TextureWrap.ClampToEdge
        };

        Assert.IsTrue(backend.TexParameterCalls >= 4);
        Assert.AreEqual(TextureFilter.LinearMipmapLinear, texture.MinFilter);
        Assert.AreEqual(TextureFilter.Linear, texture.MagFilter);
        Assert.AreEqual(TextureWrap.Repeat, texture.WrapS);
        Assert.AreEqual(TextureWrap.ClampToEdge, texture.WrapT);
        graphics.Dispose();
    }

    /// <summary>Non-2D OpenGL texture backends skip 2D allocation and bind, sample, and dispose against their target.</summary>
    [TestMethod]
    public void Non2DTarget_BindsSamplesAndDisposesAgainstTarget()
    {
        var (backend, gl) = Graphics2DTestHarness.CreateLayer();
        var textureBackend = new OpenGLTextureBackend(gl, (32u, 32u), GlTextureTarget.Texture3D);
        var texture = new Texture(textureBackend);
        var id = (uint)texture.GetGlHandle();

        Assert.AreEqual(GlTextureTarget.Texture3D, texture.GetGlTarget());
        Assert.AreEqual(0, backend.TexImage2DCalls);

        texture.MinFilter = TextureFilter.Linear;
        Assert.AreEqual(GlTextureTarget.Texture3D, backend.LastTexParameterTarget);

        texture.Bind(GlTextureUnit.Texture1);
        texture.Unbind(GlTextureUnit.Texture1);

        Assert.Throws<NotSupportedException>(() => textureBackend.Upload([0, 0, 0, 0], false));
        Assert.Throws<NotSupportedException>(() => textureBackend.UploadRegion(Vec2u.Zero, (1u, 1u), [0, 0, 0, 0]));

        texture.Dispose();
        texture.Dispose();

        Assert.AreEqual(1, backend.Deleted.Count(deleted => deleted == id));
    }
}
