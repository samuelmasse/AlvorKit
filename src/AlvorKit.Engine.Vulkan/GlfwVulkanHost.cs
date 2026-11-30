namespace AlvorKit;

/// <summary>Configures a GLFW window without an OpenGL context and boots a Vulkan 1.3 <see cref="VulkanGraphicsSession"/>.</summary>
[ExcludeFromCodeCoverage]
public class GlfwVulkanHost : IGraphicsHost
{
    /// <inheritdoc />
    public void PrepareGlfw(Glfw glfw)
    {
        if (OperatingSystem.IsMacOS())
            glfw.InitVulkanLoader(VkBackend.LoadGetInstanceProcAddr());
    }

    /// <inheritdoc />
    public void ConfigureWindow(Glfw glfw) =>
        glfw.WindowHint(GlfwWindowHint.ClientApi, GlfwClientApi.NoApi);

    /// <inheritdoc />
    public IGraphicsSession Initialize(Glfw glfw, GlfwWindow window, Injector injector, RootScope root)
    {
        var log = root.Get<Log>();
        var session = new VulkanGraphicsSession(glfw, window, log);
        injector.Add(session.Vk);
        root.With(session.RootVk)
            .With(session.FrameContext)
            .With(session);
        return session;
    }
}
