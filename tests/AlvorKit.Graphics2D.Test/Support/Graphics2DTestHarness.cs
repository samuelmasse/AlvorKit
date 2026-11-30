namespace AlvorKit;

/// <summary>Creates shared Graphics2D test fixtures.</summary>
internal static class Graphics2DTestHarness
{
    /// <summary>Creates a recording backend wrapped in a strict OpenGL layer.</summary>
    internal static (Graphics2DTestGl Backend, GlLayer Layer) CreateLayer()
    {
        var backend = new Graphics2DTestGl();
        return (backend, new GlLayer(backend));
    }

    /// <summary>Creates an OpenGL two-dimensional graphics backend over a recording GL layer.</summary>
    internal static (Graphics2DTestGl GlBackend, GlLayer Layer, OpenGLGraphics2DBackend Graphics) CreateOpenGLBackend()
    {
        var (backend, gl) = CreateLayer();
        return (backend, gl, new OpenGLGraphics2DBackend(gl, string.Empty, string.Empty));
    }
}
