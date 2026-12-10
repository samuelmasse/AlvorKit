namespace AlvorKit;

/// <summary>Active OpenGL graphics session paired with one GLFW window and engine root scope.</summary>
[ExcludeFromCodeCoverage]
public class OpenGLGraphicsSession(
    Glfw glfw,
    GlfwWindow window,
    RootGl gl,
    OpenGLGraphics2DBackend graphics2D,
    RootScope root) : IGraphicsSession, IScaledFramebufferCapture
{
    private readonly OpenGLAsyncFrameCapture asyncCapture = new(gl);
    private RootBinEmptyer? binEmptyer;
    private Vec2u canvasSize;
    private bool disposed;

    /// <inheritdoc />
    public IGraphics2DBackend Graphics2D => graphics2D;

    /// <inheritdoc />
    public ProjectionDepthRange DepthRange => ProjectionDepthRange.NegativeOneToOne;

    /// <inheritdoc />
    public TextureOrigin RenderTargetOrigin => TextureOrigin.BottomLeft;

    /// <inheritdoc />
    public void Clear(Vec4 color)
    {
        gl.Viewport(canvasSize);
        gl.ClearColor(color);
        gl.ClearDepth(1);
        gl.Clear(GlClearBufferMask.ColorBufferBit | GlClearBufferMask.DepthBufferBit);
        gl.ResetClearDepth();
        gl.ResetClearColor();
        gl.ResetViewport();
    }

    /// <inheritdoc />
    public void OnFrame()
    {
        binEmptyer ??= root.Get<RootBinEmptyer>();
        binEmptyer.Empty();
    }

    /// <inheritdoc />
    public bool BeginFrame(Vec2u canvasSize)
    {
        this.canvasSize = canvasSize;
        return canvasSize.X > 0 && canvasSize.Y > 0;
    }

    /// <inheritdoc />
    public void Present() => glfw.SwapBuffers(window);

    /// <inheritdoc />
    public void SetVSyncMode(VSyncMode mode) => glfw.SwapInterval(mode == VSyncMode.Off ? 0 : 1);

    /// <inheritdoc />
    public byte[] CaptureRgba(Vec2u size)
    {
        var width = (int)Math.Max(1u, size.X);
        var height = (int)Math.Max(1u, size.Y);
        var bottomUp = new byte[width * height * 4];
        gl.ReadPixels(((uint)width, (uint)height), GlPixelFormat.Rgba, GlPixelType.UnsignedByte, bottomUp);
        var topDown = new byte[bottomUp.Length];
        var stride = width * 4;

        for (var y = 0; y < height; y++)
            bottomUp.AsSpan((height - 1 - y) * stride, stride).CopyTo(topDown.AsSpan(y * stride, stride));

        return topDown;
    }

    /// <inheritdoc />
    public bool TryCaptureBgr24(
        Vec2u sourceSize,
        int maxWidth,
        int leadingOffset,
        out int width,
        out int height,
        out byte[] buffer) =>
        asyncCapture.TryCaptureBgr24(sourceSize, maxWidth, leadingOffset, out width, out height, out buffer);

    /// <inheritdoc />
    public void Dispose()
    {
        if (disposed)
            return;

        disposed = true;
        asyncCapture.Dispose();
        graphics2D.Dispose();
        gl.Dispose();
    }
}
