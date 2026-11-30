namespace AlvorKit;

/// <summary>OpenGL 3.3 Core renderer for <see cref="MultiApiScene"/> using <see cref="RootGl"/> directly.</summary>
internal unsafe class OpenGLMultiApiRenderer(RootGl rootGl, RootBackbuffer backbuffer) : IMultiApiRenderer
{
    private const string VertShader = """
        #version 330 core
        layout(location = 0) in vec3 inPos;
        layout(location = 1) in vec3 inColor;
        layout(location = 2) in vec2 inUv;
        uniform mat4 uMvp;
        out vec3 vColor;
        out vec2 vUv;
        void main()
        {
            vColor = inColor;
            vUv = inUv;
            gl_Position = uMvp * vec4(inPos, 1.0);
        }
        """;

    private const string FragShader = """
        #version 330 core
        in vec3 vColor;
        in vec2 vUv;
        uniform sampler2D uTex;
        uniform vec3 uAccent;
        out vec4 outColor;
        void main()
        {
            vec4 sampled = texture(uTex, vUv);
            outColor = vec4(sampled.rgb * mix(vColor, uAccent, 0.35), 1.0);
        }
        """;

    private GlLayer? gl;
    private Texture2D? texture;
    private GlProgramHandle program;
    private GlVertexArrayHandle vao;
    private int uMvp;
    private int uTex;
    private int uAccent;

    /// <inheritdoc />
    public void Load(RootCube cube, Texture2D texture)
    {
        this.texture = texture;
        gl = new RendererGl(rootGl);

        var vert = CompileShader(gl, GlShaderType.VertexShader, VertShader);
        var frag = CompileShader(gl, GlShaderType.FragmentShader, FragShader);
        program = gl.CreateProgram();
        gl.AttachShader(program, vert);
        gl.AttachShader(program, frag);
        gl.LinkProgram(program);
        gl.DetachShader(program, vert);
        gl.DetachShader(program, frag);
        gl.DeleteShader(vert);
        gl.DeleteShader(frag);

        uMvp = gl.GetUniformLocation(program, "uMvp");
        uTex = gl.GetUniformLocation(program, "uTex");
        uAccent = gl.GetUniformLocation(program, "uAccent");

        var vertices = MultiApiScene.BuildCubeVertices(cube);
        var indices = MultiApiScene.BuildCubeIndices();

        vao = gl.GenVertexArray();
        var vbo = gl.GenBuffer();
        var ebo = gl.GenBuffer();

        gl.BindVertexArray(vao);
        gl.BindBuffer(GlBufferTarget.ArrayBuffer, vbo);
        gl.BufferData(GlBufferTarget.ArrayBuffer, vertices.AsSpan(), GlBufferUsage.StaticDraw);
        gl.BindBuffer(GlBufferTarget.ElementArrayBuffer, ebo);
        gl.BufferData(GlBufferTarget.ElementArrayBuffer, indices.AsSpan(), GlBufferUsage.StaticDraw);

        var stride = sizeof(MultiApiVertex);
        gl.VertexAttribPointer(0, 3, GlVertexAttribPointerType.Float, false, stride, 0);
        gl.EnableVertexAttribArray(0);
        gl.VertexAttribPointer(1, 3, GlVertexAttribPointerType.Float, false, stride, 12);
        gl.EnableVertexAttribArray(1);
        gl.VertexAttribPointer(2, 2, GlVertexAttribPointerType.Float, false, stride, 24);
        gl.EnableVertexAttribArray(2);

        gl.UnbindBuffer(GlBufferTarget.ArrayBuffer);
        gl.UnbindVertexArray();
    }

    /// <inheritdoc />
    public void Render(MultiApiScene scene, Vec2u canvasSize)
    {
        if (gl == null || texture == null)
            return;

        backbuffer.Clear(scene.ClearColor);
        var mvp = scene.ComputeMvp(canvasSize, ProjectionDepthRange.NegativeOneToOne);

        gl.Viewport(canvasSize);
        gl.Enable(GlEnableCap.DepthTest);
        gl.DepthFunc(GlDepthFunction.Less);
        gl.Enable(GlEnableCap.CullFace);
        gl.CullFace(GlTriangleFace.Back);

        gl.UseProgram(program);
        gl.ProgramUniformMatrix4fv(program, uMvp, in mvp);
        gl.ProgramUniform1i(program, uTex, 0);
        gl.ProgramUniform3f(program, uAccent, scene.AccentTint.X, scene.AccentTint.Y, scene.AccentTint.Z);
        texture.Bind(GlTextureUnit.Texture0);
        gl.BindVertexArray(vao);
        gl.DrawElements(GlPrimitiveType.Triangles, 36, GlDrawElementsType.UnsignedInt, 0);
        gl.UnbindVertexArray();
        texture.Unbind(GlTextureUnit.Texture0);
        gl.UnuseProgram();

        gl.ResetCullFace();
        gl.Disable(GlEnableCap.CullFace);
        gl.ResetDepthFunc();
        gl.Disable(GlEnableCap.DepthTest);
        gl.ResetViewport();
    }

    /// <inheritdoc />
    public void Dispose()
    {
        gl?.Dispose();
        gl = null;
    }

    private static GlShaderHandle CompileShader(GlLayer gl, GlShaderType type, string source)
    {
        var shader = gl.CreateShader(type);
        gl.ShaderSource(shader, source);
        gl.CompileShader(shader);
        gl.GetShaderiv(shader, GlShaderParameterName.CompileStatus, out var status);

        if (status == 0)
            throw new InvalidOperationException($"OpenGL {type} compile error: {gl.GetShaderInfoLog(shader)}");

        return shader;
    }

    private class RendererGl(RootGl parent) : GlLayer(parent);
}
