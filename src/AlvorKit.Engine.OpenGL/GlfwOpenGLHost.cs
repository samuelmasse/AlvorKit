namespace AlvorKit;

/// <summary>OpenGL Core Profile graphics host that creates an OpenGL context over a GLFW window.</summary>
/// <param name="majorVersion">Minimum OpenGL major version to request.</param>
/// <param name="minorVersion">Minimum OpenGL minor version to request.</param>
public class GlfwOpenGLHost(int majorVersion, int minorVersion) : IGraphicsHost
{
    /// <summary>Default OpenGL major version guaranteed by AlvorKit across Windows, Linux, and macOS.</summary>
    public const int DefaultMajorVersion = 4;

    /// <summary>Default OpenGL minor version guaranteed by AlvorKit across Windows, Linux, and macOS.</summary>
    public const int DefaultMinorVersion = 1;

    private readonly int majorVersion = ValidateVersion(majorVersion, minorVersion);
    private readonly int minorVersion = minorVersion;

    /// <summary>Gets the requested OpenGL major version.</summary>
    public int MajorVersion => majorVersion;

    /// <summary>Gets the requested OpenGL minor version.</summary>
    public int MinorVersion => minorVersion;

    /// <summary>Creates a host requesting AlvorKit's default macOS-compatible OpenGL 4.1 Core Profile.</summary>
    public GlfwOpenGLHost() : this(DefaultMajorVersion, DefaultMinorVersion) { }

    /// <inheritdoc />
    public void PrepareGlfw(Glfw glfw) { }

    /// <inheritdoc />
    public void ConfigureWindow(Glfw glfw)
    {
        glfw.WindowHint(GlfwWindowHint.ContextVersionMajor, majorVersion);
        glfw.WindowHint(GlfwWindowHint.ContextVersionMinor, minorVersion);
        glfw.WindowHint(GlfwWindowHint.OpenGLProfile, GlfwOpenGLProfile.CoreProfile);
        glfw.WindowHint(GlfwWindowHint.OpenGLForwardCompat, true);
    }

    /// <inheritdoc />
    [ExcludeFromCodeCoverage]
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

    private static int ValidateVersion(int majorVersion, int minorVersion)
    {
        if (minorVersion < 0)
            throw new ArgumentOutOfRangeException(nameof(minorVersion), "OpenGL minor version must be non-negative.");

        if (majorVersion < DefaultMajorVersion)
            throw new ArgumentOutOfRangeException(nameof(majorVersion), $"OpenGL {majorVersion}.{minorVersion} is below 4.1 Core.");

        if (majorVersion == DefaultMajorVersion && minorVersion < DefaultMinorVersion)
            throw new ArgumentOutOfRangeException(nameof(minorVersion), $"OpenGL {majorVersion}.{minorVersion} is below 4.1 Core.");

        return majorVersion;
    }
}
