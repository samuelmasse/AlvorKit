namespace AlvorKit;

/// <summary>Launches one shared game and Blend UI over either OpenGL or Vulkan selected by CLI flag, env var, or OS default.</summary>
internal static class Program
{
    private static void Main(string[] args)
    {
        var api = ResolveApi(args);
        IGraphicsHost host = api == MultiApiChoice.Vulkan ? new GlfwVulkanHost() : new GlfwOpenGLHost();

        RootLoop.Run<MultiApiState>(
            host,
            [new UiSetup()],
            root =>
            {
                var scene = new MultiApiScene(api == MultiApiChoice.Vulkan ? "Vulkan 1.3 + Slang" : "OpenGL 3.3 Core");
                root.Add(scene);

                IMultiApiRenderer renderer = api == MultiApiChoice.Vulkan
                    ? new VulkanMultiApiRenderer(root.Get<RootVk>(), root.Get<VulkanFrameContext>(), root.Get<RootBackbuffer>())
                    : new OpenGLMultiApiRenderer(root.Get<RootGl>(), root.Get<RootBackbuffer>());
                root.Add(renderer);
            });
    }

    private static MultiApiChoice ResolveApi(string[] args)
    {
        for (var i = 0; i < args.Length; i++)
        {
            if (args[i] == "--api" && i + 1 < args.Length)
                return ParseChoice(args[i + 1]);

            if (args[i].StartsWith("--api=", StringComparison.OrdinalIgnoreCase))
                return ParseChoice(args[i]["--api=".Length..]);
        }

        var env = Environment.GetEnvironmentVariable("ALVORKIT_DEMO_API");

        if (!string.IsNullOrWhiteSpace(env))
            return ParseChoice(env);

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
