namespace AlvorKit;

/// <summary>OpenGL graphics host that creates an OpenGL context over a GLFW window.</summary>
[ExcludeFromCodeCoverage]
public class GlfwOpenGLHost : IGraphicsHost
{
    /// <inheritdoc />
    public void PrepareGlfw(Glfw glfw) { }

    /// <inheritdoc />
    public void ConfigureWindow(Glfw glfw)
    {
        if (!OperatingSystem.IsMacOS())
            return;

        glfw.WindowHint(GlfwWindowHint.ContextVersionMajor, 3);
        glfw.WindowHint(GlfwWindowHint.ContextVersionMinor, 3);
        glfw.WindowHint(GlfwWindowHint.OpenGLProfile, GlfwOpenGLProfile.CoreProfile);
    }

    /// <inheritdoc />
    public IGraphicsSession Initialize(Glfw glfw, GlfwWindow window, Injector injector, RootScope root)
    {
        glfw.MakeContextCurrent(window);
        glfw.SwapInterval(0);

        var gl = new GlBackend(glfw.GetProcAddress);
        var rootGl = new RootGl(gl);
        var graphics2D = new OpenGLGraphics2DBackend(rootGl);

        injector.Add<Gl>(gl);
        root.With(rootGl);

        return new OpenGLGraphicsSession(glfw, window, rootGl, graphics2D, root);
    }
}
