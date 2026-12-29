namespace AlvorKit;

/// <summary>Launches one shared game and Blend UI over either OpenGL or Vulkan selected by CLI flag, env var, or OS default.</summary>
internal static class Program
{
    private static int Main(string[] args)
    {
        var root = new RootCommand("Launches the shared multi-API OpenGL/Vulkan demo.");
        new ConfigBuilder()
            .WithEnvPrefix("ALVORKIT_DEMO")
            .Add<MultiApiDemoConfig>()
            .BindCommand(root, resolved =>
            {
                var config = resolved.Get<MultiApiDemoConfig>();
                var api = ResolveApi(config.Api);
                IGraphicsHost host = api == MultiApiChoice.Vulkan ? new GlfwVulkanHost() : new GlfwOpenGLHost();

                RootLoop.Run<MultiApiState>(
                    host,
                    [new UiSetup()],
                    rootScope =>
                    {
                        var scene = new MultiApiScene(api == MultiApiChoice.Vulkan ? "Vulkan 1.3 + Slang" : "OpenGL 4.1 Core");
                        rootScope.Add(scene);

                        IMultiApiRenderer renderer = api == MultiApiChoice.Vulkan
                            ? new VulkanMultiApiRenderer(
                                rootScope.Get<RootVk>(),
                                rootScope.Get<VulkanFrameContext>(),
                                rootScope.Get<RootBackbuffer>())
                            : new OpenGLMultiApiRenderer(rootScope.Get<RootGl>(), rootScope.Get<RootBackbuffer>());
                        rootScope.Add(renderer);
                    });

                return 0;
            });

        try
        {
            return root.Parse(args).Invoke(new() { EnableDefaultExceptionHandler = false });
        }
        catch (ArgumentException ex)
        {
            Console.Error.WriteLine(ex.Message);
            return 2;
        }
    }

    private static MultiApiChoice ResolveApi(string? requested)
    {
        if (!string.IsNullOrWhiteSpace(requested))
            return ParseChoice(requested);

        return OperatingSystem.IsMacOS() ? MultiApiChoice.OpenGL : MultiApiChoice.Vulkan;
    }

    private static MultiApiChoice ParseChoice(string value) => value.Trim().ToLowerInvariant() switch
    {
        "vulkan" or "vk" => MultiApiChoice.Vulkan,
        "opengl" or "gl" => MultiApiChoice.OpenGL,
        _ => throw new ArgumentException($"Unknown graphics API '{value}'. Expected 'vulkan' or 'opengl'."),
    };

    private enum MultiApiChoice
    {
        Vulkan,
        OpenGL,
    }
}
