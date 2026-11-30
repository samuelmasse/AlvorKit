namespace AlvorKit;

/// <summary>Presents and configures swap interval for an OpenGL-backed GLFW window.</summary>
[ExcludeFromCodeCoverage]
public class GlfwOpenGLPresenter(Glfw glfw, GlfwWindow window) : IGraphicsPresenter
{
    /// <inheritdoc />
    public void Present() => glfw.SwapBuffers(window);

    /// <inheritdoc />
    public void SetVSync(bool enabled) => glfw.SwapInterval(enabled ? 1 : 0);
}
