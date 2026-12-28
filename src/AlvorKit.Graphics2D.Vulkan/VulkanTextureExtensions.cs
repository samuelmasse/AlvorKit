namespace AlvorKit;

/// <summary>Vulkan-specific helpers for inspecting the native Vulkan resources backing a <see cref="Texture"/>.</summary>
public static class VulkanTextureExtensions
{
    /// <summary>Returns the owned Vulkan texture backend implementation backing <paramref name="texture"/>.</summary>
    public static VulkanTextureBackend GetVulkanBackend(this Texture texture) =>
        texture.Backend as VulkanTextureBackend
        ?? throw new InvalidOperationException("Texture is not backed by Vulkan.");

    /// <summary>Returns the sampled Vulkan texture interface backing <paramref name="texture"/>.</summary>
    public static IVulkanSampledTexture GetVulkanSampledTexture(this Texture texture) =>
        texture.Backend as IVulkanSampledTexture
        ?? throw new InvalidOperationException("Texture does not expose a Vulkan sampled texture.");

    /// <summary>Returns the native Vulkan image handle backing <paramref name="texture"/>.</summary>
    public static VkImage GetVkImage(this Texture texture) => texture.GetVulkanBackend().Image;

    /// <summary>Returns the native Vulkan image view handle backing <paramref name="texture"/>.</summary>
    public static VkImageView GetVkImageView(this Texture texture) => texture.GetVulkanSampledTexture().ImageView;

    /// <summary>Returns the native Vulkan sampler handle backing <paramref name="texture"/>.</summary>
    public static VkSampler GetVkSampler(this Texture texture) => texture.GetVulkanSampledTexture().Sampler;
}
