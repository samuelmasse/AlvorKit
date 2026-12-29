namespace AlvorKit;

/// <summary>Startup configuration for the multi-API OpenGL/Vulkan demo.</summary>
internal record MultiApiDemoConfig
{
    /// <summary>Gets the requested graphics API (<c>vulkan</c>/<c>vk</c> or <c>opengl</c>/<c>gl</c>).</summary>
    [ConfigOption("Graphics API to run (vulkan, vk, opengl, or gl).")]
    public string? Api { get; init; }
}
