namespace AlvorKit;

/// <summary>Active Vulkan 1.3 graphics session paired with one GLFW window and engine root scope.</summary>
[ExcludeFromCodeCoverage]
public unsafe class VulkanGraphicsSession : IGraphicsSession
{
    /// <summary>Number of frames allowed concurrently in flight on the GPU.</summary>
    public const int FramesInFlight = 2;

    private static readonly Vector128<byte> BgraToRgbaMask = Vector128.Create(
        (byte)2, 1, 0, 3, 6, 5, 4, 7, 10, 9, 8, 11, 14, 13, 12, 15);
    private readonly VulkanDeviceHandles handles;
    private readonly RuntimeServices services;
    private readonly FrameSync[] frameSync;
    private SessionState state;
    private bool disposed;

    /// <summary>Gets the native Vulkan command surface.</summary>
    public Vk Vk => handles.Vk;

    /// <summary>Gets the root Vulkan resource ownership layer.</summary>
    public RootVk RootVk => services.RootVk;

    /// <summary>Gets the per-frame active target and command-buffer context.</summary>
    public VulkanFrameContext FrameContext => services.FrameContext;

    /// <summary>Gets the cumulative count of Vulkan validation-layer errors observed in this process.</summary>
    public int ValidationErrorCount => VulkanDeviceSetup.ValidationErrorCount;

    /// <inheritdoc />
    public IGraphics2DBackend Graphics2D => services.Graphics2D;

    /// <inheritdoc />
    public ProjectionDepthRange DepthRange => ProjectionDepthRange.ZeroToOne;

    /// <inheritdoc />
    public TextureOrigin RenderTargetOrigin => TextureOrigin.TopLeft;

    /// <summary>Creates a complete Vulkan 1.3 session over <paramref name="window"/>.</summary>
    public VulkanGraphicsSession(Glfw glfw, GlfwWindow window, Log? log)
    {
        handles = VulkanDeviceSetup.Create(glfw, window, log);
        glfw.GetFramebufferSize(window, out var width, out var height);
        var initialSize = new Vec2u((uint)Math.Max(1, width), (uint)Math.Max(1, height));

        var allocator = new VulkanMemoryAllocator(handles.Vk, handles.PhysicalDevice, handles.Device);
        var deletions = new VulkanDeferredDeletionQueue(handles.Vk, handles.Device, allocator, FramesInFlight);
        var rootVk = new RootVk(handles.Vk, handles.PhysicalDevice, handles.Device, allocator, deletions);
        var immediate = new VulkanImmediateSubmitter(
            handles.Vk, handles.Device, allocator, handles.GraphicsQueue, handles.QueueFamilyIndex);
        var swapchain = new VulkanSwapchain(
            handles.Vk,
            handles.PhysicalDevice,
            handles.Device,
            handles.Surface,
            allocator,
            initialSize,
            VSyncMode.Off,
            FramesInFlight);

        var frameContext = new VulkanFrameContext(handles.Vk, immediate);
        frameContext.SetFormats(swapchain.ColorFormat, swapchain.DepthFormat);
        var graphics2D = new VulkanGraphics2DBackend(rootVk, immediate, frameContext, FramesInFlight);
        var offscreen = new VulkanOffscreenTargets(handles.Vk, handles.Device, allocator, FramesInFlight);

        services = new(allocator, deletions, rootVk, immediate, swapchain, frameContext, graphics2D, offscreen);
        frameSync = CreateFrameSync(handles.Vk, handles.Device, handles.QueueFamilyIndex);
        state = new() { VSyncMode = VSyncMode.Off };
    }

    /// <inheritdoc />
    public void Clear(Vec4 color)
    {
        if (!services.FrameContext.IsFrameActive)
            return;

        var vk = handles.Vk;
        var ctx = services.FrameContext;
        ctx.EnsureColorAttachmentLayout();
        ctx.EnsureDepthAttachmentLayout();

        var colorClear = new VkClearValue();
        colorClear.Color.Float32[0] = color.X;
        colorClear.Color.Float32[1] = color.Y;
        colorClear.Color.Float32[2] = color.Z;
        colorClear.Color.Float32[3] = color.W;

        var depthClear = new VkClearValue
        {
            DepthStencil = new() { Depth = 1.0f, Stencil = 0 },
        };

        var colorAttachment = new VkRenderingAttachmentInfo
        {
            ImageView = ctx.ColorImageView,
            ImageLayout = VkImageLayout.ColorAttachmentOptimal,
            LoadOp = VkAttachmentLoadOp.Clear,
            StoreOp = VkAttachmentStoreOp.Store,
            ClearValue = colorClear,
        };
        var depthAttachment = new VkRenderingAttachmentInfo
        {
            ImageView = ctx.DepthImageView,
            ImageLayout = VkImageLayout.DepthAttachmentOptimal,
            LoadOp = VkAttachmentLoadOp.Clear,
            StoreOp = VkAttachmentStoreOp.Store,
            ClearValue = depthClear,
        };
        var renderingInfo = new VkRenderingInfo
        {
            RenderArea = new() { Offset = default, Extent = ctx.Extent },
            LayerCount = 1,
            ColorAttachmentCount = 1,
            PColorAttachments = &colorAttachment,
            PDepthAttachment = &depthAttachment,
        };

        vk.CmdBeginRendering(ctx.CommandBuffer, &renderingInfo);
        vk.CmdEndRendering(ctx.CommandBuffer);
        ctx.MarkRendered();
    }

    /// <inheritdoc />
    public void OnFrame() { }

    /// <inheritdoc />
    public bool BeginFrame(Vec2u canvasSize)
    {
        if (disposed || canvasSize.X == 0 || canvasSize.Y == 0)
            return false;

        var extent = services.Swapchain.Extent;

        if (state.SwapchainDirty || extent.Width != canvasSize.X || extent.Height != canvasSize.Y)
        {
            services.Swapchain.Recreate(canvasSize, state.VSyncMode);
            services.FrameContext.SetFormats(services.Swapchain.ColorFormat, services.Swapchain.DepthFormat);
            state.SwapchainDirty = false;
        }

        var sync = frameSync[state.FrameIndex];
        var fence = sync.InFlightFence;
        handles.Vk.WaitForFences(handles.Device, 1, &fence, VkBool32.True, ulong.MaxValue).EnsureSuccess("vkWaitForFences");

        services.Deletions.BeginFrameSlot(state.FrameIndex);
        services.Graphics2D.BeginFrame(state.FrameIndex);

        uint imageIndex = 0;
        var acquire = handles.Vk.AcquireNextImageKHR(
            handles.Device,
            services.Swapchain.Handle,
            ulong.MaxValue,
            sync.ImageAvailable,
            VkFence.Null,
            &imageIndex);

        if (acquire == VkResult.ErrorOutOfDateKhr)
        {
            services.Swapchain.Recreate(canvasSize, state.VSyncMode);
            services.FrameContext.SetFormats(services.Swapchain.ColorFormat, services.Swapchain.DepthFormat);
            acquire = handles.Vk.AcquireNextImageKHR(
                handles.Device,
                services.Swapchain.Handle,
                ulong.MaxValue,
                sync.ImageAvailable,
                VkFence.Null,
                &imageIndex);
        }

        if (acquire is not (VkResult.Success or VkResult.SuboptimalKhr))
            return false;

        if (acquire == VkResult.SuboptimalKhr)
            state.SwapchainDirty = true;

        handles.Vk.ResetCommandPool(handles.Device, sync.CommandPool, VkCommandPoolResetFlags.None).EnsureSuccess("vkResetCommandPool");
        var beginInfo = new VkCommandBufferBeginInfo { Flags = VkCommandBufferUsageFlags.OneTimeSubmit };
        handles.Vk.BeginCommandBuffer(sync.CommandBuffer, &beginInfo).EnsureSuccess("vkBeginCommandBuffer");

        state.ImageIndex = imageIndex;
        state.FrameSubmitted = false;
        services.FrameContext.Begin(
            sync.CommandBuffer,
            services.Swapchain.GetImage(imageIndex),
            services.Swapchain.GetImageView(imageIndex),
            services.Swapchain.GetImageLayout(imageIndex),
            services.Swapchain.GetDepthImage(state.FrameIndex),
            services.Swapchain.GetDepthImageView(state.FrameIndex),
            services.Swapchain.Extent,
            state.FrameIndex);
        return true;
    }

    /// <summary>
    /// Opens an offscreen Vulkan frame targeting a per-slot device-local image matched to the session formats,
    /// bypassing WSI swapchain acquire and presentation for high-throughput headless capture.
    /// </summary>
    public bool BeginOffscreenFrame(Vec2u canvasSize)
    {
        if (disposed || canvasSize.X == 0 || canvasSize.Y == 0)
            return false;

        services.Offscreen.Ensure(canvasSize, services.Swapchain.ColorFormat, services.Swapchain.DepthFormat);

        var slot = state.FrameIndex;
        var sync = frameSync[slot];
        var fence = sync.InFlightFence;
        handles.Vk.WaitForFences(handles.Device, 1, &fence, VkBool32.True, ulong.MaxValue).EnsureSuccess("vkWaitForFences");

        services.Deletions.BeginFrameSlot(slot);
        services.Graphics2D.BeginFrame(slot);

        handles.Vk.ResetCommandPool(handles.Device, sync.CommandPool, VkCommandPoolResetFlags.None).EnsureSuccess("vkResetCommandPool");
        var beginInfo = new VkCommandBufferBeginInfo { Flags = VkCommandBufferUsageFlags.OneTimeSubmit };
        handles.Vk.BeginCommandBuffer(sync.CommandBuffer, &beginInfo).EnsureSuccess("vkBeginCommandBuffer");

        state.FrameSubmitted = false;
        services.FrameContext.Begin(
            sync.CommandBuffer,
            services.Offscreen.GetColorImage(slot),
            services.Offscreen.GetColorView(slot),
            services.Offscreen.GetColorLayout(slot),
            services.Offscreen.GetDepthImage(slot),
            services.Offscreen.GetDepthView(slot),
            services.Offscreen.Extent,
            slot);
        return true;
    }

    /// <summary>
    /// Enqueues a GPU-to-host readback copy for the active offscreen frame, submits asynchronously without waiting
    /// on the GPU fence, advances the frame-in-flight slot, and returns the submitted slot index.
    /// </summary>
    public int SubmitOffscreenReadback()
    {
        var ctx = services.FrameContext;

        if (!ctx.IsFrameActive || state.FrameSubmitted || !services.Offscreen.IsInitialized)
            return -1;

        var slot = state.FrameIndex;

        if (!ctx.HasRenderedTarget)
            Clear((0f, 0f, 0f, 1f));

        var extent = services.Offscreen.Extent;
        var readback = services.Offscreen.GetReadbackBuffer(slot);
        ctx.TransitionColorLayout(VkImageLayout.TransferSrcOptimal);
        services.Offscreen.SetColorLayout(slot, VkImageLayout.TransferSrcOptimal);

        var copy = new VkBufferImageCopy
        {
            BufferOffset = 0,
            BufferRowLength = 0,
            BufferImageHeight = 0,
            ImageSubresource = new()
            {
                AspectMask = VkImageAspectFlags.Color,
                MipLevel = 0,
                BaseArrayLayer = 0,
                LayerCount = 1,
            },
            ImageOffset = default,
            ImageExtent = new() { Width = extent.Width, Height = extent.Height, Depth = 1 },
        };
        handles.Vk.CmdCopyImageToBuffer(
            ctx.CommandBuffer,
            ctx.ColorImage,
            VkImageLayout.TransferSrcOptimal,
            readback.Buffer,
            1,
            &copy);

        var sync = frameSync[slot];
        handles.Vk.EndCommandBuffer(sync.CommandBuffer).EnsureSuccess("vkEndCommandBuffer");

        var fence = sync.InFlightFence;
        handles.Vk.ResetFences(handles.Device, 1, &fence).EnsureSuccess("vkResetFences");

        var cmdInfo = new VkCommandBufferSubmitInfo { CommandBuffer = sync.CommandBuffer };
        var submitInfo = new VkSubmitInfo2
        {
            CommandBufferInfoCount = 1,
            PCommandBufferInfos = &cmdInfo,
        };
        handles.Vk.QueueSubmit2(handles.GraphicsQueue, 1, &submitInfo, fence).EnsureSuccess("vkQueueSubmit2");
        state.FrameSubmitted = true;
        ctx.End();
        state.FrameIndex = (slot + 1) % FramesInFlight;
        return slot;
    }

    /// <summary>
    /// Waits for a previously submitted offscreen frame <paramref name="slot"/> to finish on the GPU and copies
    /// its pixels into tightly packed top-down RGBA8 <paramref name="destination"/>.
    /// </summary>
    public bool CompleteOffscreenReadbackInto(int slot, Span<byte> destination)
    {
        if (disposed || !services.Offscreen.IsInitialized || slot < 0 || slot >= FramesInFlight)
            return false;

        var byteCount = services.Offscreen.ByteCount;

        if (destination.Length < byteCount)
            return false;

        var fence = frameSync[slot].InFlightFence;
        handles.Vk.WaitForFences(handles.Device, 1, &fence, VkBool32.True, ulong.MaxValue).EnsureSuccess("vkWaitForFences");

        var readback = services.Offscreen.GetReadbackBuffer(slot);
        var src = new ReadOnlySpan<byte>((void*)readback.MappedPointer, byteCount);
        var dst = destination[..byteCount];

        if (IsBgraFormat(services.Swapchain.ColorFormat))
            CopyBgraToRgba(src, dst);
        else src.CopyTo(dst);

        return true;
    }

    /// <summary>Waits until any submitted GPU work in offscreen <paramref name="slot"/> has completed.</summary>
    public void WaitForOffscreenSlot(int slot)
    {
        if (disposed || slot < 0 || slot >= FramesInFlight)
            return;

        var fence = frameSync[slot].InFlightFence;
        handles.Vk.WaitForFences(handles.Device, 1, &fence, VkBool32.True, ulong.MaxValue).EnsureSuccess("vkWaitForFences");
    }

    /// <inheritdoc />
    public byte[] CaptureRgba(Vec2u size)
    {
        var extent = services.Swapchain.Extent;
        var width = (int)Math.Max(1u, extent.Width);
        var height = (int)Math.Max(1u, extent.Height);
        var pixels = new byte[width * height * 4];
        CaptureRgbaInto(size, pixels);
        return pixels;
    }

    /// <summary>
    /// Reads the current drawable framebuffer into caller-owned tightly packed top-down RGBA8 storage,
    /// reusing a persistent host-visible staging buffer across frames.
    /// </summary>
    public bool CaptureRgbaInto(Vec2u size, Span<byte> destination)
    {
        var ctx = services.FrameContext;
        var extent = services.Swapchain.Extent;
        var width = (int)Math.Max(1u, extent.Width);
        var height = (int)Math.Max(1u, extent.Height);
        var byteCount = width * height * 4;

        if (!ctx.IsFrameActive || state.FrameSubmitted || destination.Length < byteCount)
            return false;

        if (!ctx.HasRenderedTarget)
            Clear((0f, 0f, 0f, 1f));

        var readback = EnsureReadbackBuffer((ulong)byteCount);
        ctx.TransitionColorLayout(VkImageLayout.TransferSrcOptimal);
        var copy = new VkBufferImageCopy
        {
            BufferOffset = 0,
            BufferRowLength = 0,
            BufferImageHeight = 0,
            ImageSubresource = new()
            {
                AspectMask = VkImageAspectFlags.Color,
                MipLevel = 0,
                BaseArrayLayer = 0,
                LayerCount = 1,
            },
            ImageOffset = default,
            ImageExtent = new() { Width = (uint)width, Height = (uint)height, Depth = 1 },
        };
        handles.Vk.CmdCopyImageToBuffer(
            ctx.CommandBuffer,
            ctx.ColorImage,
            VkImageLayout.TransferSrcOptimal,
            readback.Buffer,
            1,
            &copy);

        SubmitCurrentFrame();

        var fence = frameSync[state.FrameIndex].InFlightFence;
        handles.Vk.WaitForFences(handles.Device, 1, &fence, VkBool32.True, ulong.MaxValue).EnsureSuccess("vkWaitForFences");

        var src = new ReadOnlySpan<byte>((void*)readback.MappedPointer, byteCount);
        var dst = destination[..byteCount];

        if (IsBgraFormat(ctx.ColorFormat))
            CopyBgraToRgba(src, dst);
        else src.CopyTo(dst);

        return true;
    }

    /// <inheritdoc />
    public void Present()
    {
        var ctx = services.FrameContext;

        if (!ctx.IsFrameActive)
            return;

        if (!state.FrameSubmitted)
            SubmitCurrentFrame();

        ctx.End();

        var renderFinished = services.Swapchain.GetRenderFinishedSemaphore(state.ImageIndex);
        var swapchain = services.Swapchain.Handle;
        var imageIndex = state.ImageIndex;
        var presentInfo = new VkPresentInfoKHR
        {
            WaitSemaphoreCount = 1,
            PWaitSemaphores = &renderFinished,
            SwapchainCount = 1,
            PSwapchains = &swapchain,
            PImageIndices = &imageIndex,
        };

        var result = handles.Vk.QueuePresentKHR(handles.GraphicsQueue, &presentInfo);

        if (result is VkResult.ErrorOutOfDateKhr or VkResult.SuboptimalKhr)
            state.SwapchainDirty = true;
        else
            result.EnsureSuccess("vkQueuePresentKHR");

        state.FrameIndex = (state.FrameIndex + 1) % FramesInFlight;
    }

    /// <inheritdoc />
    public void SetVSyncMode(VSyncMode mode)
    {
        if (state.VSyncMode == mode)
            return;

        state.VSyncMode = mode;
        state.SwapchainDirty = true;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (disposed)
            return;

        disposed = true;
        handles.Vk.DeviceWaitIdle(handles.Device);

        services.Graphics2D.Dispose();
        services.RootVk.Dispose();
        services.Swapchain.Dispose();
        services.ImmediateSubmitter.Dispose();

        foreach (var sync in frameSync)
        {
            handles.Vk.DestroyFence(handles.Device, sync.InFlightFence, null);
            handles.Vk.DestroySemaphore(handles.Device, sync.ImageAvailable, null);
            handles.Vk.DestroyCommandPool(handles.Device, sync.CommandPool, null);
        }

        services.Deletions.DrainAll();
        services.Offscreen.Dispose();
        ReleaseReadbackBuffer();
        services.Allocator.Dispose();
        handles.Vk.DestroyDevice(handles.Device, null);
        handles.Vk.DestroySurfaceKHR(handles.Instance, handles.Surface, null);

        if (!handles.DebugMessenger.IsNull)
            handles.Vk.DestroyDebugUtilsMessengerEXT(handles.Instance, handles.DebugMessenger, null);

        handles.Vk.DestroyInstance(handles.Instance, null);
    }

    private void SubmitCurrentFrame()
    {
        var ctx = services.FrameContext;

        if (!ctx.HasRenderedTarget)
            Clear((0f, 0f, 0f, 1f));

        ctx.TransitionColorLayout(VkImageLayout.PresentSrcKhr);
        services.Swapchain.SetImageLayout(state.ImageIndex, VkImageLayout.PresentSrcKhr);

        var sync = frameSync[state.FrameIndex];
        handles.Vk.EndCommandBuffer(sync.CommandBuffer).EnsureSuccess("vkEndCommandBuffer");

        var fence = sync.InFlightFence;
        handles.Vk.ResetFences(handles.Device, 1, &fence).EnsureSuccess("vkResetFences");

        var waitSem = new VkSemaphoreSubmitInfo
        {
            Semaphore = sync.ImageAvailable,
            StageMask = VkPipelineStageFlags2.ColorAttachmentOutput,
        };
        var cmdInfo = new VkCommandBufferSubmitInfo
        {
            CommandBuffer = sync.CommandBuffer,
        };
        var signalSem = new VkSemaphoreSubmitInfo
        {
            Semaphore = services.Swapchain.GetRenderFinishedSemaphore(state.ImageIndex),
            StageMask = VkPipelineStageFlags2.AllCommands,
        };
        var submitInfo = new VkSubmitInfo2
        {
            WaitSemaphoreInfoCount = 1,
            PWaitSemaphoreInfos = &waitSem,
            CommandBufferInfoCount = 1,
            PCommandBufferInfos = &cmdInfo,
            SignalSemaphoreInfoCount = 1,
            PSignalSemaphoreInfos = &signalSem,
        };
        handles.Vk.QueueSubmit2(handles.GraphicsQueue, 1, &submitInfo, fence).EnsureSuccess("vkQueueSubmit2");
        state.FrameSubmitted = true;
    }

    private VulkanBuffer EnsureReadbackBuffer(ulong size)
    {
        if (!state.ReadbackBuffer.IsNull && state.ReadbackBuffer.Size >= size)
            return state.ReadbackBuffer;

        ReleaseReadbackBuffer();
        state.ReadbackBuffer = CreateReadbackBuffer(size);
        return state.ReadbackBuffer;
    }

    private void ReleaseReadbackBuffer()
    {
        if (state.ReadbackBuffer.IsNull)
            return;

        handles.Vk.DestroyBuffer(handles.Device, state.ReadbackBuffer.Buffer, null);
        services.Allocator.Free(state.ReadbackBuffer.Allocation);
        state.ReadbackBuffer = default;
    }

    private static void CopyBgraToRgba(ReadOnlySpan<byte> src, Span<byte> dst)
    {
        var i = 0;

        if (Vector128.IsHardwareAccelerated)
        {
            var limit = src.Length - 16;

            for (; i <= limit; i += 16)
            {
                var v = Vector128.LoadUnsafe(ref MemoryMarshal.GetReference(src), (nuint)i);
                var swapped = Vector128.Shuffle(v, BgraToRgbaMask);
                swapped.StoreUnsafe(ref MemoryMarshal.GetReference(dst), (nuint)i);
            }
        }

        for (; i < src.Length; i += 4)
        {
            dst[i] = src[i + 2];
            dst[i + 1] = src[i + 1];
            dst[i + 2] = src[i];
            dst[i + 3] = src[i + 3];
        }
    }

    private VulkanBuffer CreateReadbackBuffer(ulong size)
    {
        var info = new VkBufferCreateInfo
        {
            Size = size,
            Usage = VkBufferUsageFlags.TransferDst,
            SharingMode = VkSharingMode.Exclusive,
        };
        VkBuffer handle = default;
        handles.Vk.CreateBuffer(handles.Device, &info, null, &handle).EnsureSuccess("vkCreateBuffer");

        VkMemoryRequirements req = default;
        handles.Vk.GetBufferMemoryRequirements(handles.Device, handle, &req);
        var allocation = services.Allocator.Allocate(req, VulkanMemoryUsage.GpuToCpu, isOptimalImage: false);
        handles.Vk.BindBufferMemory(handles.Device, handle, allocation.Memory, allocation.Offset).EnsureSuccess("vkBindBufferMemory");
        return new(handle, allocation, size);
    }

    private static bool IsBgraFormat(VkFormat format) =>
        format is VkFormat.B8g8r8a8Unorm or VkFormat.B8g8r8a8Srgb;

    private static FrameSync[] CreateFrameSync(Vk vk, VkDevice device, uint queueFamily)
    {
        var result = new FrameSync[FramesInFlight];

        for (var i = 0; i < FramesInFlight; i++)
        {
            var poolInfo = new VkCommandPoolCreateInfo
            {
                QueueFamilyIndex = queueFamily,
                Flags = VkCommandPoolCreateFlags.Transient,
            };
            VkCommandPool pool = default;
            vk.CreateCommandPool(device, &poolInfo, null, &pool).EnsureSuccess("vkCreateCommandPool");

            var allocInfo = new VkCommandBufferAllocateInfo
            {
                CommandPool = pool,
                Level = VkCommandBufferLevel.Primary,
                CommandBufferCount = 1,
            };
            VkCommandBuffer cmd = default;
            vk.AllocateCommandBuffers(device, &allocInfo, &cmd).EnsureSuccess("vkAllocateCommandBuffers");

            var semInfo = new VkSemaphoreCreateInfo();
            VkSemaphore sem = default;
            vk.CreateSemaphore(device, &semInfo, null, &sem).EnsureSuccess("vkCreateSemaphore");

            var fenceInfo = new VkFenceCreateInfo { Flags = VkFenceCreateFlags.Signaled };
            VkFence fence = default;
            vk.CreateFence(device, &fenceInfo, null, &fence).EnsureSuccess("vkCreateFence");

            result[i] = new(pool, cmd, sem, fence);
        }

        return result;
    }

    private readonly record struct RuntimeServices(
        VulkanMemoryAllocator Allocator,
        VulkanDeferredDeletionQueue Deletions,
        RootVk RootVk,
        VulkanImmediateSubmitter ImmediateSubmitter,
        VulkanSwapchain Swapchain,
        VulkanFrameContext FrameContext,
        VulkanGraphics2DBackend Graphics2D,
        VulkanOffscreenTargets Offscreen);

    private readonly record struct FrameSync(
        VkCommandPool CommandPool,
        VkCommandBuffer CommandBuffer,
        VkSemaphore ImageAvailable,
        VkFence InFlightFence);

    private struct SessionState
    {
        internal int FrameIndex;
        internal uint ImageIndex;
        internal VSyncMode VSyncMode;
        internal bool SwapchainDirty;
        internal bool FrameSubmitted;
        internal VulkanBuffer ReadbackBuffer;
    }
}
