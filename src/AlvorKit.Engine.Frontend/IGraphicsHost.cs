namespace AlvorKit;

/// <summary>Creates and initializes one graphics API runtime over a GLFW window.</summary>
public interface IGraphicsHost
{
    /// <summary>Configures platform loader hooks on <paramref name="glfw"/> before <c>glfwInit</c> runs.</summary>
    void PrepareGlfw(Glfw glfw);

    /// <summary>Configures GLFW window hints before the native window is created.</summary>
    void ConfigureWindow(Glfw glfw);

    /// <summary>Creates the graphics session and registers API-specific root services for <paramref name="window"/>.</summary>
    IGraphicsSession Initialize(Glfw glfw, GlfwWindow window, Injector injector, RootScope root);
}
