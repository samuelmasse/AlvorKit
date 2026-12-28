namespace AlvorKit;

/// <summary>Vulkan texture backend exposing a sampled image view and sampler for descriptor binding.</summary>
public interface IVulkanSampledTexture : ITextureBackend
{
    /// <summary>Gets the Vulkan image view bound for shader sampling.</summary>
    VkImageView ImageView { get; }

    /// <summary>Gets the Vulkan sampler bound alongside <see cref="ImageView"/>.</summary>
    VkSampler Sampler { get; }
}
