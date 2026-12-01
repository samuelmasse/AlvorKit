namespace AlvorKit;

/// <summary>OpenGL 3.3+ Core Profile implementation of <see cref="IGraphics2DBackend"/>.</summary>
public class OpenGLGraphics2DBackend : IGraphics2DBackend
{
    private readonly GlLayer gl;
    private readonly int maxTextureSlots;
    private readonly ShaderProgram program;
    private readonly QuadVertexArray vertexArray;
    private GlFramebufferHandle readFramebuffer;
    private GlFramebufferHandle drawFramebuffer;
    private bool disposed;

    /// <inheritdoc />
    public int MaxTextureSlots => maxTextureSlots;

    /// <summary>Creates an OpenGL two-dimensional backend using the built-in sprite shader.</summary>
    public OpenGLGraphics2DBackend(GlLayer gl)
        : this(gl, SpriteBatchShaderSource.Vert(), SpriteBatchShaderSource.Frag(QueryTextureSlots(gl))) { }

    /// <summary>Creates an OpenGL two-dimensional backend with custom GLSL shader source.</summary>
    public OpenGLGraphics2DBackend(GlLayer gl, string vertCode, string fragCode)
    {
        this.gl = gl;
        maxTextureSlots = QueryTextureSlots(gl);

        using var vertStage = new ShaderStage(gl, nameof(SpriteBatch), vertCode, GlShaderType.VertexShader);
        using var fragStage = new ShaderStage(gl, nameof(SpriteBatch), fragCode, GlShaderType.FragmentShader);
        program = new(gl, nameof(SpriteBatch), [vertStage, fragStage]);

        var indexBuffer = new QuadIndexBuffer(gl);
        var vertexBuffer = new QuadVertexBuffer<SpriteBatchVertex>(gl, SpriteBatchVertex.Size);
        vertexArray = new(gl, new SpriteBatchShaderDescriptor(gl).SetAttribPointers, vertexBuffer, indexBuffer);
        SetupSamplerUniforms();
    }

    /// <inheritdoc />
    public ITextureBackend CreateTexture(Vec2u size) => new OpenGLTextureBackend(gl, size);

    /// <inheritdoc />
    public void CopyTextureRegions(ITextureBackend source, ITextureBackend destination, ReadOnlySpan<TextureCopyRegion> regions)
    {
        var glSource = RequireTexture(source);
        var glDestination = RequireTexture(destination);
        EnsureCopyFramebuffers();

        gl.BindFramebuffer(GlFramebufferTarget.ReadFramebuffer, readFramebuffer);
        gl.FramebufferTexture2D(
            GlFramebufferTarget.ReadFramebuffer,
            GlFramebufferAttachment.ColorAttachment0,
            GlTextureTarget.Texture2D,
            glSource.Id,
            0);
        gl.ReadBuffer(GlReadBufferMode.ColorAttachment0);

        gl.BindFramebuffer(GlFramebufferTarget.DrawFramebuffer, drawFramebuffer);
        gl.FramebufferTexture2D(
            GlFramebufferTarget.DrawFramebuffer,
            GlFramebufferAttachment.ColorAttachment0,
            GlTextureTarget.Texture2D,
            glDestination.Id,
            0);
        gl.DrawBuffer(GlDrawBufferMode.ColorAttachment0);

        gl.ClearColor(0f, 0f, 0f, 0f);
        gl.Clear(GlClearBufferMask.ColorBufferBit);
        gl.ResetClearColor();

        foreach (var region in regions)
        {
            var sx0 = (int)region.SourceOrigin.X;
            var sy0 = (int)region.SourceOrigin.Y;
            var sx1 = sx0 + (int)region.Size.X;
            var sy1 = sy0 + (int)region.Size.Y;
            var dx0 = (int)region.DestinationOrigin.X;
            var dy0 = (int)region.DestinationOrigin.Y;
            var dx1 = dx0 + (int)region.Size.X;
            var dy1 = dy0 + (int)region.Size.Y;
            gl.BlitFramebuffer(sx0, sy0, sx1, sy1, dx0, dy0, dx1, dy1, GlClearBufferMask.ColorBufferBit, GlBlitFramebufferFilter.Nearest);
        }

        gl.ResetDrawBuffers();
        gl.UnbindFramebuffer(GlFramebufferTarget.DrawFramebuffer);
        gl.ResetReadBuffer();
        gl.UnbindFramebuffer(GlFramebufferTarget.ReadFramebuffer);
    }

    /// <inheritdoc />
    public void Flush(
        ReadOnlySpan<SpriteBatchVertex> vertices,
        ReadOnlySpan<SpriteBatchSection> sections,
        ReadOnlySpan<Texture> textures,
        Box2 viewport,
        Vec2 canvasSize)
    {
        if (vertices.Length == 0)
            return;

        var (origin, size) = ResolveGlViewport(canvasSize, viewport);
        gl.Viewport(origin, size);
        gl.Enable(GlEnableCap.Blend);
        gl.Enable(GlEnableCap.CullFace);
        gl.BlendFuncSeparate(
            GlBlendingFactor.SrcAlpha,
            GlBlendingFactor.OneMinusSrcAlpha,
            GlBlendingFactor.One,
            GlBlendingFactor.OneMinusSrcAlpha);
        gl.CullFace(GlTriangleFace.Back);

        vertexArray.VertexBuffer.Transfer(vertices);
        gl.UseProgram(program.Id);
        gl.BindVertexArray(vertexArray.Id);
        vertexArray.IndexBuffer.EnsureCapacity(vertices.Length);

        var offset = 0;

        for (var i = 0; i < sections.Length; i++)
        {
            var section = sections[i];
            var sectionTextures = textures.Slice(section.TextureStart, section.TextureCount);

            for (var j = 0; j < sectionTextures.Length; j++)
                RequireTexture(sectionTextures[j].Backend).Bind(TextureUnit(j));

            gl.DrawElements(GlPrimitiveType.Triangles, section.Count / 4 * 6, GlDrawElementsType.UnsignedInt, (nint)(offset * 6));

            for (var j = sectionTextures.Length - 1; j >= 0; j--)
                RequireTexture(sectionTextures[j].Backend).Unbind(TextureUnit(j));

            offset += section.Count;
        }

        gl.UnbindVertexArray();
        gl.UnuseProgram();
        gl.ResetCullFace();
        gl.ResetBlendFuncSeparate();
        gl.Disable(GlEnableCap.CullFace);
        gl.Disable(GlEnableCap.Blend);
        gl.ResetViewport();
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (disposed)
            return;

        disposed = true;

        if (readFramebuffer.Handle != 0)
            gl.DeleteFramebuffer(readFramebuffer);

        if (drawFramebuffer.Handle != 0)
            gl.DeleteFramebuffer(drawFramebuffer);

        program.Dispose();
        vertexArray.Dispose();
        vertexArray.VertexBuffer.Dispose();
        vertexArray.IndexBuffer.Dispose();
    }

    /// <summary>Converts a top-left canvas viewport rectangle into OpenGL bottom-left viewport coordinates.</summary>
    public static (Vec2i Origin, Vec2u Size) ResolveGlViewport(Vec2 canvasSize, Box2 viewport) =>
        (
            (
                (int)MathF.Round(viewport.Min.X),
                (int)MathF.Round(canvasSize.Y - viewport.Max.Y)),
            (
                (uint)Math.Max(0, (int)MathF.Round(viewport.Size.X)),
                (uint)Math.Max(0, (int)MathF.Round(viewport.Size.Y))));

    private void SetupSamplerUniforms()
    {
        gl.UseProgram(program.Id);

        for (var i = 0; i < maxTextureSlots; i++)
        {
            var location = gl.GetUniformLocation(program.Id, $"texSamplers[{i}]");
            gl.Uniform1i(location, i);
        }

        gl.UnuseProgram();
    }

    private void EnsureCopyFramebuffers()
    {
        if (readFramebuffer.Handle == 0)
            readFramebuffer = gl.GenFramebuffer();

        if (drawFramebuffer.Handle == 0)
            drawFramebuffer = gl.GenFramebuffer();
    }

    private static int QueryTextureSlots(GlLayer gl)
    {
        gl.GetIntegerv(GlGetPName.MaxTextureImageUnits, out var slots);
        return slots;
    }

    private static GlTextureUnit TextureUnit(int index) => (GlTextureUnit)((uint)GlTextureUnit.Texture0 + (uint)index);

    private static OpenGLTextureBackend RequireTexture(ITextureBackend texture) =>
        texture as OpenGLTextureBackend
        ?? throw new InvalidOperationException("Texture backend does not belong to OpenGL.");
}
