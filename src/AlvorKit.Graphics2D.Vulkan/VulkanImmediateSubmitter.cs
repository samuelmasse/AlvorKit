namespace AlvorKit;

/// <summary>Executes one-shot synchronous GPU transfer and layout-transition commands on a Vulkan graphics queue.</summary>
public unsafe class VulkanImmediateSubmitter : IDisposable
{
    private readonly Vk vk;
    private readonly VkDevice device;
    private readonly VkQueue queue;
    private readonly VulkanTextureStaging staging;
    private readonly Lock sync = new();
    private TransferState state;

    /// <summary>Creates transfer handles and a reusable staging buffer on <paramref name="queueFamilyIndex"/>.</summary>
    public VulkanImmediateSubmitter(
        Vk vk,
        VkDevice device,
        VulkanMemoryAllocator allocator,
        VkQueue queue,
        uint queueFamilyIndex)
    {
        this.vk = vk;
        this.device = device;
        this.queue = queue;
        staging = new(vk, device, allocator);

        var poolInfo = new VkCommandPoolCreateInfo
        {
            QueueFamilyIndex = queueFamilyIndex,
            Flags = VkCommandPoolCreateFlags.Transient | VkCommandPoolCreateFlags.ResetCommandBuffer,
        };
        VkCommandPool pool = default;
        vk.CreateCommandPool(device, &poolInfo, null, &pool).EnsureSuccess("vkCreateCommandPool");

        var allocInfo = new VkCommandBufferAllocateInfo
        {
            CommandPool = pool,
            Level = VkCommandBufferLevel.Primary,
            CommandBufferCount = 1,
        };
        VkCommandBuffer buffer = default;
        vk.AllocateCommandBuffers(device, &allocInfo, &buffer).EnsureSuccess("vkAllocateCommandBuffers");

        var fenceInfo = new VkFenceCreateInfo();
        VkFence createdFence = default;
        vk.CreateFence(device, &fenceInfo, null, &createdFence).EnsureSuccess("vkCreateFence");

        state = new()
        {
            CommandPool = pool,
            CommandBuffer = buffer,
            Fence = createdFence,
        };
    }

    /// <summary>Opens a transfer batch scope so subsequent uploads share one command buffer and staging slab.</summary>
    public TransferBatchScope BeginBatch()
    {
        lock (sync)
        {
            ObjectDisposedException.ThrowIf(state.Disposed, this);
            state.BatchDepth++;
            return TransferBatchScope.Create(this);
        }
    }

    /// <summary>Closes one active transfer batch level, flushing and waiting when the outermost batch completes.</summary>
    public void EndBatch()
    {
        lock (sync)
        {
            if (state.Disposed || state.BatchDepth == 0)
                return;

            state.BatchDepth--;

            if (state.BatchDepth == 0)
                FlushBatchLocked();
        }
    }

    /// <summary>Records, submits, and waits for a synchronous one-shot command buffer, or appends to an open batch.</summary>
    public void Submit(Action<VkCommandBuffer> record)
    {
        ArgumentNullException.ThrowIfNull(record);

        lock (sync)
        {
            ObjectDisposedException.ThrowIf(state.Disposed, this);

            if (state.BatchDepth > 0)
            {
                EnsureBatchRecordingLocked();
                record(state.CommandBuffer);
                return;
            }

            BeginCommandBuffer();
            record(state.CommandBuffer);
            SubmitAndWait();
        }
    }

    /// <summary>Copies <paramref name="data"/> into offset 0 of the reusable staging buffer, records, submits, and waits.</summary>
    public void SubmitWithStaging(ReadOnlySpan<byte> data, Action<VkCommandBuffer, VkBuffer> record)
    {
        ArgumentNullException.ThrowIfNull(record);

        lock (sync)
        {
            ObjectDisposedException.ThrowIf(state.Disposed, this);

            if (state.BatchDepth > 0)
                FlushBatchLocked();

            var stagingBuffer = staging.Copy(data);
            BeginCommandBuffer();
            record(state.CommandBuffer, stagingBuffer);
            SubmitAndWait();
        }
    }

    /// <summary>Copies <paramref name="data"/> into the staging buffer and records commands using its aligned byte offset.</summary>
    public void SubmitWithStagingOffset(ReadOnlySpan<byte> data, Action<VkCommandBuffer, VkBuffer, ulong> record)
    {
        ArgumentNullException.ThrowIfNull(record);

        lock (sync)
        {
            ObjectDisposedException.ThrowIf(state.Disposed, this);

            if (state.BatchDepth == 0)
            {
                var stagingBuffer = staging.Copy(data);
                BeginCommandBuffer();
                record(state.CommandBuffer, stagingBuffer, 0ul);
                SubmitAndWait();
                return;
            }

            var needed = (ulong)data.Length;

            if (!state.BatchRecording && staging.Capacity < Math.Max(needed, VulkanTextureStaging.BatchMinCapacity))
                staging.EnsureBatchCapacity(needed);

            if (!staging.TryCopyAt(data, ref state.StagingCursor, out var offset))
            {
                FlushBatchLocked();
                staging.EnsureBatchCapacity(needed);

                if (!staging.TryCopyAt(data, ref state.StagingCursor, out offset))
                    throw new InvalidOperationException($"Staging buffer could not accommodate {needed} bytes.");
            }

            EnsureBatchRecordingLocked();
            record(state.CommandBuffer, staging.Buffer, offset);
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

    /// <summary>Destroys the reusable staging buffer, immediate fence, and transient command pool.</summary>
    public void Dispose()
    {
        lock (sync)
        {
            if (state.Disposed)
                return;

            FlushBatchLocked();
            state.Disposed = true;
            state.BatchDepth = 0;
            staging.Dispose();
            vk.DestroyFence(device, state.Fence, null);
            vk.DestroyCommandPool(device, state.CommandPool, null);
        }
    }

    private void EnsureBatchRecordingLocked()
    {
        if (state.BatchRecording)
            return;

        BeginCommandBuffer();
        state.BatchRecording = true;
    }

    private void FlushBatchLocked()
    {
        if (state.BatchRecording)
        {
            state.BatchRecording = false;
            SubmitAndWait();
        }

        state.StagingCursor = 0ul;
    }

    private void BeginCommandBuffer()
    {
        vk.ResetCommandBuffer(state.CommandBuffer, VkCommandBufferResetFlags.None).EnsureSuccess("vkResetCommandBuffer");

        var beginInfo = new VkCommandBufferBeginInfo
        {
            Flags = VkCommandBufferUsageFlags.OneTimeSubmit,
        };
        vk.BeginCommandBuffer(state.CommandBuffer, &beginInfo).EnsureSuccess("vkBeginCommandBuffer");
    }

    private void SubmitAndWait()
    {
        vk.EndCommandBuffer(state.CommandBuffer).EnsureSuccess("vkEndCommandBuffer");

        var cmdSubmit = new VkCommandBufferSubmitInfo { CommandBuffer = state.CommandBuffer };
        var submitInfo = new VkSubmitInfo2
        {
            CommandBufferInfoCount = 1,
            PCommandBufferInfos = &cmdSubmit,
        };
        vk.QueueSubmit2(queue, 1, &submitInfo, state.Fence).EnsureSuccess("vkQueueSubmit2");
        var f = state.Fence;
        vk.WaitForFences(device, 1, &f, VkBool32.True, ulong.MaxValue).EnsureSuccess("vkWaitForFences");
        vk.ResetFences(device, 1, &f).EnsureSuccess("vkResetFences");
    }

    private static (VkPipelineStageFlags2 Stage, VkAccessFlags2 Access) StageAndAccessFor(VkImageLayout layout) => layout switch
    {
        VkImageLayout.Undefined => (VkPipelineStageFlags2.TopOfPipe, VkAccessFlags2.None),
        VkImageLayout.TransferDstOptimal => (
            VkPipelineStageFlags2.Copy | VkPipelineStageFlags2.Blit | VkPipelineStageFlags2.Clear,
            VkAccessFlags2.TransferWrite),
        VkImageLayout.TransferSrcOptimal => (VkPipelineStageFlags2.Copy | VkPipelineStageFlags2.Blit, VkAccessFlags2.TransferRead),
        VkImageLayout.ShaderReadOnlyOptimal => (VkPipelineStageFlags2.FragmentShader, VkAccessFlags2.ShaderSampledRead),
        VkImageLayout.ColorAttachmentOptimal => (
            VkPipelineStageFlags2.ColorAttachmentOutput,
            VkAccessFlags2.ColorAttachmentRead | VkAccessFlags2.ColorAttachmentWrite),
        VkImageLayout.DepthAttachmentOptimal => (
            VkPipelineStageFlags2.EarlyFragmentTests | VkPipelineStageFlags2.LateFragmentTests,
            VkAccessFlags2.DepthStencilAttachmentRead | VkAccessFlags2.DepthStencilAttachmentWrite),
        VkImageLayout.DepthReadOnlyOptimal => (
            VkPipelineStageFlags2.EarlyFragmentTests | VkPipelineStageFlags2.LateFragmentTests | VkPipelineStageFlags2.FragmentShader,
            VkAccessFlags2.DepthStencilAttachmentRead | VkAccessFlags2.ShaderSampledRead),
        VkImageLayout.PresentSrcKhr => (VkPipelineStageFlags2.BottomOfPipe, VkAccessFlags2.None),
        _ => (VkPipelineStageFlags2.AllCommands, VkAccessFlags2.MemoryRead | VkAccessFlags2.MemoryWrite),
    };

    /// <summary>Scoped transfer batch handle that flushes queued uploads when the outermost batch closes.</summary>
    public struct TransferBatchScope : IDisposable
    {
        private VulkanImmediateSubmitter? owner;

        internal static TransferBatchScope Create(VulkanImmediateSubmitter submitter) => new() { owner = submitter };

        /// <summary>Closes this batch scope and flushes queued GPU transfers if this was the outermost batch.</summary>
        public void Dispose()
        {
            var submitter = owner;
            owner = null;
            submitter?.EndBatch();
        }
    }

    private struct TransferState
    {
        public VkCommandPool CommandPool;
        public VkCommandBuffer CommandBuffer;
        public VkFence Fence;
        public int BatchDepth;
        public bool BatchRecording;
        public ulong StagingCursor;
        public bool Disposed;
    }
}
