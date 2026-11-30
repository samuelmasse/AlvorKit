namespace AlvorKit;

/// <summary>Supplies the active Vulkan command buffer and color render target to <see cref="VulkanGraphics2DBackend"/>.</summary>
public interface IVulkanRenderTargetProvider
{
    /// <summary>Gets the open command buffer recording the current frame.</summary>
    VkCommandBuffer CommandBuffer { get; }

    /// <summary>Gets the active swapchain or offscreen color image view.</summary>
    VkImageView ColorImageView { get; }

    /// <summary>Gets the pixel format of the active color attachment.</summary>
    VkFormat ColorFormat { get; }

    /// <summary>Gets the physical pixel extent of the active color attachment.</summary>
    VkExtent2D Extent { get; }

    /// <summary>Gets whether the active color attachment has already been cleared or rendered into this frame.</summary>
    bool HasRenderedTarget { get; }

    /// <summary>Transitions the active color image into <see cref="VkImageLayout.ColorAttachmentOptimal"/> if needed.</summary>
    void EnsureColorAttachmentLayout();

    /// <summary>Marks the active color attachment as containing valid rendered content for subsequent passes.</summary>
    void MarkRendered();
}
