namespace AlvorKit;

/// <summary>Presents and configures swap interval for an OpenGL-backed GLFW window.</summary>
[ExcludeFromCodeCoverage]
public class GlfwOpenGLPresenter(Glfw glfw, GlfwWindow window) : IGraphicsPresenter
{
    /// <inheritdoc />
    public void Present() => glfw.SwapBuffers(window);

    /// <inheritdoc />
    public void SetVSyncMode(VSyncMode mode) => glfw.SwapInterval(mode == VSyncMode.Off ? 0 : 1);
}
