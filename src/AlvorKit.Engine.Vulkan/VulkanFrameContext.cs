namespace AlvorKit;

/// <summary>Exposes the active frame's Vulkan command buffer, swapchain color target, depth target, and transfer submitter.</summary>
[Root]
public unsafe class VulkanFrameContext(Vk vk, VulkanImmediateSubmitter immediateSubmitter) : IVulkanRenderTargetProvider
{
    private FrameState state;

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

    /// <summary>Gets the monotonically increasing frame sequence number across <see cref="Begin"/> calls.</summary>
    public long FrameNumber => state.FrameNumber;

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
        {
            if (state.HasRenderedTarget)
                EmitColorPassBarrier();

            return;
        }

        var barrier = new VkImageMemoryBarrier2
        {
            SrcStageMask = state.ColorLayout is VkImageLayout.Undefined or VkImageLayout.PresentSrcKhr
                ? VkPipelineStageFlags2.ColorAttachmentOutput
                : VkPipelineStageFlags2.AllCommands,
            SrcAccessMask = state.ColorLayout is VkImageLayout.Undefined or VkImageLayout.PresentSrcKhr
                ? VkAccessFlags2.None
                : VkAccessFlags2.MemoryRead | VkAccessFlags2.MemoryWrite,
            DstStageMask = VkPipelineStageFlags2.ColorAttachmentOutput,
            DstAccessMask = VkAccessFlags2.ColorAttachmentRead | VkAccessFlags2.ColorAttachmentWrite,
            OldLayout = state.ColorLayout,
            NewLayout = VkImageLayout.ColorAttachmentOptimal,
            SrcQueueFamilyIndex = VkConstants.QueueFamilyIgnored,
            DstQueueFamilyIndex = VkConstants.QueueFamilyIgnored,
            Image = state.ColorImage,
            SubresourceRange = new()
            {
                AspectMask = VkImageAspectFlags.Color,
                BaseMipLevel = 0,
                LevelCount = 1,
                BaseArrayLayer = 0,
                LayerCount = 1,
            },
        };
        var dependency = new VkDependencyInfo { ImageMemoryBarrierCount = 1, PImageMemoryBarriers = &barrier };
        vk.CmdPipelineBarrier2(state.CommandBuffer, &dependency);
        state.ColorLayout = VkImageLayout.ColorAttachmentOptimal;
    }

    /// <summary>Transitions the active depth image into <see cref="VkImageLayout.DepthAttachmentOptimal"/> if needed.</summary>
    public void EnsureDepthAttachmentLayout()
    {
        if (state.DepthLayout == VkImageLayout.DepthAttachmentOptimal)
        {
            if (state.HasRenderedTarget)
                EmitDepthPassBarrier();

            return;
        }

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

    private void EmitColorPassBarrier()
    {
        var barrier = new VkMemoryBarrier2
        {
            SrcStageMask = VkPipelineStageFlags2.ColorAttachmentOutput,
            SrcAccessMask = VkAccessFlags2.ColorAttachmentWrite,
            DstStageMask = VkPipelineStageFlags2.ColorAttachmentOutput,
            DstAccessMask = VkAccessFlags2.ColorAttachmentRead | VkAccessFlags2.ColorAttachmentWrite,
        };
        var dependency = new VkDependencyInfo { MemoryBarrierCount = 1, PMemoryBarriers = &barrier };
        vk.CmdPipelineBarrier2(state.CommandBuffer, &dependency);
    }

    private void EmitDepthPassBarrier()
    {
        var depthStages = VkPipelineStageFlags2.EarlyFragmentTests | VkPipelineStageFlags2.LateFragmentTests;
        var barrier = new VkMemoryBarrier2
        {
            SrcStageMask = depthStages,
            SrcAccessMask = VkAccessFlags2.DepthStencilAttachmentWrite,
            DstStageMask = depthStages,
            DstAccessMask = VkAccessFlags2.DepthStencilAttachmentRead | VkAccessFlags2.DepthStencilAttachmentWrite,
        };
        var dependency = new VkDependencyInfo { MemoryBarrierCount = 1, PMemoryBarriers = &barrier };
        vk.CmdPipelineBarrier2(state.CommandBuffer, &dependency);
    }

    /// <inheritdoc />
    public void MarkRendered() => state.HasRenderedTarget = true;

    /// <summary>Records the active swapchain color and depth formats for pipeline creation.</summary>
    public void SetFormats(VkFormat colorFormat, VkFormat depthFormat)
    {
        state.ColorFormat = colorFormat;
        state.DepthFormat = depthFormat;
    }

    /// <summary>Opens the frame context for recording commands into <paramref name="commandBuffer"/>.</summary>
    public void Begin(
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
            FrameNumber = state.FrameNumber + 1,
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

    /// <summary>Closes the active frame context after submission.</summary>
    public void End() => state.IsFrameActive = false;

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
        internal long FrameNumber;
        internal bool IsFrameActive;
        internal bool HasRenderedTarget;
    }
}
