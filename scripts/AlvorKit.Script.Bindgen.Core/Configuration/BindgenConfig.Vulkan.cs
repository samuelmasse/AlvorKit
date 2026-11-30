namespace AlvorKit;

/// <summary>Vulkan registry configuration for one native library binding.</summary>
public sealed partial class BindgenConfig
{
    /// <summary>Target Vulkan core version (such as <c>1.3</c>) used for feature selection.</summary>
    public string? VkVersion { get; set; }

    /// <summary>Vulkan registry extensions explicitly included after core feature selection.</summary>
    public string[] VkExtensions { get; set; } = [];
}
