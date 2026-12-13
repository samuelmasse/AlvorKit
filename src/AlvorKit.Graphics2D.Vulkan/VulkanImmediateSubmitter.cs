namespace AlvorKit;

/// <summary>Executes one-shot synchronous GPU transfer and layout-transition commands on a Vulkan graphics queue.</summary>
public unsafe class VulkanImmediateSubmitter : IDisposable
{
    private readonly Vk vk;
    private readonly VkDevice device;
    private readonly VkQueue queue;
    private readonly VkCommandPool commandPool;
    private readonly VkCommandBuffer commandBuffer;
    private readonly VkFence fence;
    private readonly Lock sync = new();
    private bool disposed;

    /// <summary>Creates a transient command pool, single command buffer, and fence bound to <paramref name="queueFamilyIndex"/>.</summary>
    public VulkanImmediateSubmitter(Vk vk, VkDevice device, VkQueue queue, uint queueFamilyIndex)
    {
        this.vk = vk;
        this.device = device;
        this.queue = queue;

        var poolInfo = new VkCommandPoolCreateInfo
        {
            QueueFamilyIndex = queueFamilyIndex,
            Flags = VkCommandPoolCreateFlags.Transient | VkCommandPoolCreateFlags.ResetCommandBuffer,
        };
        VkCommandPool pool = default;
        vk.CreateCommandPool(device, &poolInfo, null, &pool).EnsureSuccess("vkCreateCommandPool");
        commandPool = pool;

        var allocInfo = new VkCommandBufferAllocateInfo
        {
            CommandPool = commandPool,
            Level = VkCommandBufferLevel.Primary,
            CommandBufferCount = 1,
        };
        VkCommandBuffer buffer = default;
        vk.AllocateCommandBuffers(device, &allocInfo, &buffer).EnsureSuccess("vkAllocateCommandBuffers");
        commandBuffer = buffer;

        var fenceInfo = new VkFenceCreateInfo();
        VkFence createdFence = default;
        vk.CreateFence(device, &fenceInfo, null, &createdFence).EnsureSuccess("vkCreateFence");
        fence = createdFence;
    }

    /// <summary>Records, submits, and waits for a synchronous one-shot command buffer.</summary>
    public void Submit(Action<VkCommandBuffer> record)
    {
        ArgumentNullException.ThrowIfNull(record);

        lock (sync)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            vk.ResetCommandBuffer(commandBuffer, VkCommandBufferResetFlags.None).EnsureSuccess("vkResetCommandBuffer");

            var beginInfo = new VkCommandBufferBeginInfo
            {
                Flags = VkCommandBufferUsageFlags.OneTimeSubmit,
            };
            vk.BeginCommandBuffer(commandBuffer, &beginInfo).EnsureSuccess("vkBeginCommandBuffer");

            record(commandBuffer);

            vk.EndCommandBuffer(commandBuffer).EnsureSuccess("vkEndCommandBuffer");

            var cmdSubmit = new VkCommandBufferSubmitInfo { CommandBuffer = commandBuffer };
            var submitInfo = new VkSubmitInfo2
            {
                CommandBufferInfoCount = 1,
                PCommandBufferInfos = &cmdSubmit,
            };
            vk.QueueSubmit2(queue, 1, &submitInfo, fence).EnsureSuccess("vkQueueSubmit2");
            var f = fence;
            vk.WaitForFences(device, 1, &f, VkBool32.True, ulong.MaxValue).EnsureSuccess("vkWaitForFences");
            vk.ResetFences(device, 1, &f).EnsureSuccess("vkResetFences");
        }
    }

    /// <summary>Records a Vulkan 1.3 Synchronization2 image layout barrier for all mip levels.</summary>
    public static void TransitionImageLayout(
        Vk vk,
        VkCommandBuffer commandBuffer,
        VkImage image,
        VkImageLayout oldLayout,
        VkImageLayout newLayout,
        uint mipLevels,
        VkImageAspectFlags aspectMask) =>
        TransitionImageLayoutRange(vk, commandBuffer, image, oldLayout, newLayout, 0, mipLevels, aspectMask);

    /// <summary>Records a Vulkan 1.3 Synchronization2 image layout barrier for a specific mip range on layer 0.</summary>
    public static void TransitionImageLayoutRange(
        Vk vk,
        VkCommandBuffer commandBuffer,
        VkImage image,
        VkImageLayout oldLayout,
        VkImageLayout newLayout,
        uint baseMipLevel,
        uint levelCount,
        VkImageAspectFlags aspectMask) =>
        TransitionImageLayoutRange(vk, commandBuffer, image, oldLayout, newLayout, baseMipLevel, levelCount, 0, 1, aspectMask);

    /// <summary>Records a Vulkan 1.3 Synchronization2 image layout barrier for a specific mip and array-layer range.</summary>
    public static void TransitionImageLayoutRange(
        Vk vk,
        VkCommandBuffer commandBuffer,
        VkImage image,
        VkImageLayout oldLayout,
        VkImageLayout newLayout,
        uint baseMipLevel,
        uint levelCount,
        uint baseArrayLayer,
        uint layerCount,
        VkImageAspectFlags aspectMask)
    {
        if (oldLayout == newLayout)
            return;

        var (srcStage, srcAccess) = oldLayout == VkImageLayout.PresentSrcKhr
            ? (VkPipelineStageFlags2.ColorAttachmentOutput, VkAccessFlags2.None)
            : StageAndAccessFor(oldLayout);
        var (dstStage, dstAccess) = StageAndAccessFor(newLayout);

        var barrier = new VkImageMemoryBarrier2
        {
            SrcStageMask = srcStage,
            SrcAccessMask = srcAccess,
            DstStageMask = dstStage,
            DstAccessMask = dstAccess,
            OldLayout = oldLayout,
            NewLayout = newLayout,
            SrcQueueFamilyIndex = VkConstants.QueueFamilyIgnored,
            DstQueueFamilyIndex = VkConstants.QueueFamilyIgnored,
            Image = image,
            SubresourceRange = new()
            {
                AspectMask = aspectMask,
                BaseMipLevel = baseMipLevel,
                LevelCount = levelCount,
                BaseArrayLayer = baseArrayLayer,
                LayerCount = layerCount,
            },
        };

        var dependency = new VkDependencyInfo
        {
            ImageMemoryBarrierCount = 1,
            PImageMemoryBarriers = &barrier,
        };
        vk.CmdPipelineBarrier2(commandBuffer, &dependency);
    }

    /// <summary>Destroys the immediate fence and transient command pool.</summary>
    public void Dispose()
    {
        lock (sync)
        {
            if (disposed)
                return;

            disposed = true;
            vk.DestroyFence(device, fence, null);
            vk.DestroyCommandPool(device, commandPool, null);
        }
    }

    private static (VkPipelineStageFlags2 Stage, VkAccessFlags2 Access) StageAndAccessFor(VkImageLayout layout) => layout switch
    {
        VkImageLayout.Undefined => (VkPipelineStageFlags2.TopOfPipe, VkAccessFlags2.None),
        VkImageLayout.TransferDstOptimal => (VkPipelineStageFlags2.Copy | VkPipelineStageFlags2.Blit | VkPipelineStageFlags2.Clear, VkAccessFlags2.TransferWrite),
        VkImageLayout.TransferSrcOptimal => (VkPipelineStageFlags2.Copy | VkPipelineStageFlags2.Blit, VkAccessFlags2.TransferRead),
        VkImageLayout.ShaderReadOnlyOptimal => (VkPipelineStageFlags2.FragmentShader, VkAccessFlags2.ShaderSampledRead),
        VkImageLayout.ColorAttachmentOptimal => (VkPipelineStageFlags2.ColorAttachmentOutput, VkAccessFlags2.ColorAttachmentRead | VkAccessFlags2.ColorAttachmentWrite),
        VkImageLayout.DepthAttachmentOptimal => (
            VkPipelineStageFlags2.EarlyFragmentTests | VkPipelineStageFlags2.LateFragmentTests,
            VkAccessFlags2.DepthStencilAttachmentRead | VkAccessFlags2.DepthStencilAttachmentWrite),
        VkImageLayout.DepthReadOnlyOptimal => (
            VkPipelineStageFlags2.EarlyFragmentTests | VkPipelineStageFlags2.LateFragmentTests | VkPipelineStageFlags2.FragmentShader,
            VkAccessFlags2.DepthStencilAttachmentRead | VkAccessFlags2.ShaderSampledRead),
        VkImageLayout.PresentSrcKhr => (VkPipelineStageFlags2.BottomOfPipe, VkAccessFlags2.None),
        _ => (VkPipelineStageFlags2.AllCommands, VkAccessFlags2.MemoryRead | VkAccessFlags2.MemoryWrite),
    };
}
