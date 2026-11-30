namespace AlvorKit;

/// <summary>Exposes the active frame's Vulkan command buffer, swapchain color target, depth target, and transfer submitter.</summary>
[Root]
public class VulkanFrameContext(Vk vk, VulkanImmediateSubmitter immediateSubmitter, ShaderCompiler shaderCompiler) : IVulkanRenderTargetProvider
{
    private FrameState state;

    /// <summary>Gets the shared Slang shader compiler for compiling application shaders at runtime.</summary>
    public ShaderCompiler ShaderCompiler => shaderCompiler;

    /// <summary>Gets the one-shot synchronous transfer submitter for static mesh and texture uploads.</summary>
    public VulkanImmediateSubmitter ImmediateSubmitter => immediateSubmitter;

    /// <inheritdoc />
    public VkCommandBuffer CommandBuffer => state.CommandBuffer;

    /// <summary>Gets the active swapchain color image.</summary>
    public VkImage ColorImage => state.ColorImage;

    /// <inheritdoc />
    public VkImageView ColorImageView => state.ColorImageView;

    /// <inheritdoc />
    public VkFormat ColorFormat => state.ColorFormat;

    /// <summary>Gets the active swapchain-matched depth image.</summary>
    public VkImage DepthImage => state.DepthImage;

    /// <summary>Gets the active swapchain-matched depth image view.</summary>
    public VkImageView DepthImageView => state.DepthImageView;

    /// <summary>Gets the depth buffer pixel format.</summary>
    public VkFormat DepthFormat => state.DepthFormat;

    /// <inheritdoc />
    public VkExtent2D Extent => state.Extent;

    /// <summary>Gets the current frame-in-flight slot index (0 or 1).</summary>
    public int FrameIndex => state.FrameIndex;

    /// <summary>Gets whether a frame is currently open for command recording.</summary>
    public bool IsFrameActive => state.IsFrameActive;

    /// <inheritdoc />
    public bool HasRenderedTarget => state.HasRenderedTarget;

    /// <summary>Gets the current tracked image layout of the active swapchain color image.</summary>
    public VkImageLayout ColorLayout => state.ColorLayout;

    /// <inheritdoc />
    public void EnsureColorAttachmentLayout()
    {
        if (state.ColorLayout == VkImageLayout.ColorAttachmentOptimal)
            return;

        VulkanImmediateSubmitter.TransitionImageLayout(
            vk,
            state.CommandBuffer,
            state.ColorImage,
            state.ColorLayout,
            VkImageLayout.ColorAttachmentOptimal,
            1,
            VkImageAspectFlags.Color);
        state.ColorLayout = VkImageLayout.ColorAttachmentOptimal;
    }

    /// <summary>Transitions the active depth image into <see cref="VkImageLayout.DepthAttachmentOptimal"/> if needed.</summary>
    public void EnsureDepthAttachmentLayout()
    {
        if (state.DepthLayout == VkImageLayout.DepthAttachmentOptimal)
            return;

        VulkanImmediateSubmitter.TransitionImageLayout(
            vk,
            state.CommandBuffer,
            state.DepthImage,
            state.DepthLayout,
            VkImageLayout.DepthAttachmentOptimal,
            1,
            VkImageAspectFlags.Depth);
        state.DepthLayout = VkImageLayout.DepthAttachmentOptimal;
    }

    /// <inheritdoc />
    public void MarkRendered() => state.HasRenderedTarget = true;

    internal void SetFormats(VkFormat colorFormat, VkFormat depthFormat)
    {
        state.ColorFormat = colorFormat;
        state.DepthFormat = depthFormat;
    }

    internal void Begin(
        VkCommandBuffer commandBuffer,
        VkImage colorImage,
        VkImageView colorImageView,
        VkImageLayout colorLayout,
        VkImage depthImage,
        VkImageView depthImageView,
        VkExtent2D extent,
        int frameIndex)
    {
        state = state with
        {
            CommandBuffer = commandBuffer,
            ColorImage = colorImage,
            ColorImageView = colorImageView,
            ColorLayout = colorLayout,
            DepthImage = depthImage,
            DepthImageView = depthImageView,
            DepthLayout = VkImageLayout.Undefined,
            Extent = extent,
            FrameIndex = frameIndex,
            IsFrameActive = true,
            HasRenderedTarget = false,
        };
    }

    internal void TransitionColorLayout(VkImageLayout newLayout)
    {
        if (state.ColorLayout == newLayout)
            return;

        VulkanImmediateSubmitter.TransitionImageLayout(
            vk,
            state.CommandBuffer,
            state.ColorImage,
            state.ColorLayout,
            newLayout,
            1,
            VkImageAspectFlags.Color);
        state.ColorLayout = newLayout;
    }

    internal void End() => state.IsFrameActive = false;

    private struct FrameState
    {
        internal VkCommandBuffer CommandBuffer;
        internal VkImage ColorImage;
        internal VkImageView ColorImageView;
        internal VkFormat ColorFormat;
        internal VkImageLayout ColorLayout;
        internal VkImage DepthImage;
        internal VkImageView DepthImageView;
        internal VkFormat DepthFormat;
        internal VkImageLayout DepthLayout;
        internal VkExtent2D Extent;
        internal int FrameIndex;
        internal bool IsFrameActive;
        internal bool HasRenderedTarget;
    }
}
