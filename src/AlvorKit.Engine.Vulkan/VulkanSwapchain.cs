namespace AlvorKit;

/// <summary>Manages the Vulkan swapchain, swapchain image views, per-image present semaphores, and matching depth attachment.</summary>
internal unsafe class VulkanSwapchain : IDisposable
{
    private readonly Vk vk;
    private readonly VkPhysicalDevice physicalDevice;
    private readonly VkDevice device;
    private readonly VkSurfaceKHR surface;
    private readonly VulkanMemoryAllocator allocator;
    private readonly int framesInFlight;
    private readonly bool supportsImmediate;
    private readonly bool supportsMailbox;
    private SwapchainState state;
    private bool disposed;

    internal VkSwapchainKHR Handle => state.Swapchain;
    internal VkFormat ColorFormat => state.ColorFormat;
    internal VkFormat DepthFormat => state.DepthFormat;
    internal VkExtent2D Extent => state.Extent;
    internal int ImageCount => state.Images.Length;

    internal VkImage GetDepthImage(int frameIndex) => state.DepthImages[frameIndex].Image;
    internal VkImageView GetDepthImageView(int frameIndex) => state.DepthImageViews[frameIndex];

    internal VkImage GetImage(uint index) => state.Images[index];
    internal VkImageView GetImageView(uint index) => state.ImageViews[index];
    internal VkImageLayout GetImageLayout(uint index) => state.ImageLayouts[index];
    internal void SetImageLayout(uint index, VkImageLayout layout) => state.ImageLayouts[index] = layout;
    internal VkSemaphore GetRenderFinishedSemaphore(uint index) => state.RenderFinishedSemaphores[index];

    internal VulkanSwapchain(
        Vk vk,
        VkPhysicalDevice physicalDevice,
        VkDevice device,
        VkSurfaceKHR surface,
        VulkanMemoryAllocator allocator,
        Vec2u requestedSize,
        VSyncMode vsyncMode,
        int framesInFlight)
    {
        this.vk = vk;
        this.physicalDevice = physicalDevice;
        this.device = device;
        this.surface = surface;
        this.allocator = allocator;
        this.framesInFlight = Math.Max(1, framesInFlight);
        QueryPresentModeSupport(vk, physicalDevice, surface, out supportsImmediate, out supportsMailbox);
        state = new() { DepthFormat = SelectDepthFormat(vk, physicalDevice) };
        Build(requestedSize, vsyncMode);
    }

    internal void Recreate(Vec2u requestedSize, VSyncMode vsyncMode)
    {
        vk.DeviceWaitIdle(device).EnsureSuccess("vkDeviceWaitIdle");
        Build(requestedSize, vsyncMode);
    }

    public void Dispose()
    {
        if (disposed)
            return;

        disposed = true;
        DestroyCurrent(destroySwapchain: true);
    }

    private void Build(Vec2u requestedSize, VSyncMode vsyncMode)
    {
        VkSurfaceCapabilitiesKHR caps = default;
        vk.GetPhysicalDeviceSurfaceCapabilitiesKHR(physicalDevice, surface, &caps).EnsureSuccess("vkGetPhysicalDeviceSurfaceCapabilitiesKHR");

        var surfaceFormat = ChooseSurfaceFormat(vk, physicalDevice, surface);
        var presentMode = ChoosePresentMode(vsyncMode);
        var extent = ChooseExtent(caps, requestedSize);

        var imageCount = caps.MinImageCount + 1;

        if (caps.MaxImageCount > 0 && imageCount > caps.MaxImageCount)
            imageCount = caps.MaxImageCount;

        var imageUsage = VkImageUsageFlags.ColorAttachment | VkImageUsageFlags.TransferSrc;

        if ((caps.SupportedUsageFlags & VkImageUsageFlags.TransferDst) != 0)
            imageUsage |= VkImageUsageFlags.TransferDst;

        var oldSwapchain = state.Swapchain;
        var createInfo = new VkSwapchainCreateInfoKHR
        {
            Surface = surface,
            MinImageCount = imageCount,
            ImageFormat = surfaceFormat.Format,
            ImageColorSpace = surfaceFormat.ColorSpace,
            ImageExtent = extent,
            ImageArrayLayers = 1,
            ImageUsage = imageUsage,
            ImageSharingMode = VkSharingMode.Exclusive,
            PreTransform = caps.CurrentTransform,
            CompositeAlpha = ChooseCompositeAlpha(caps),
            PresentMode = presentMode,
            Clipped = VkBool32.True,
            OldSwapchain = oldSwapchain,
        };

        VkSwapchainKHR newSwapchain = default;
        vk.CreateSwapchainKHR(device, &createInfo, null, &newSwapchain).EnsureSuccess("vkCreateSwapchainKHR");

        DestroyCurrent(destroySwapchain: false);

        if (!oldSwapchain.IsNull)
            vk.DestroySwapchainKHR(device, oldSwapchain, null);

        uint actualCount = 0;
        vk.GetSwapchainImagesKHR(device, newSwapchain, &actualCount, null).EnsureSuccess("vkGetSwapchainImagesKHR");
        var images = new VkImage[actualCount];

        fixed (VkImage* pImages = images)
            vk.GetSwapchainImagesKHR(device, newSwapchain, &actualCount, pImages).EnsureSuccess("vkGetSwapchainImagesKHR");

        var views = new VkImageView[actualCount];
        var layouts = new VkImageLayout[actualCount];
        var semaphores = new VkSemaphore[actualCount];

        for (var i = 0; i < actualCount; i++)
        {
            var viewInfo = new VkImageViewCreateInfo
            {
                Image = images[i],
                ViewType = VkImageViewType.Vk2d,
                Format = surfaceFormat.Format,
                SubresourceRange = new()
                {
                    AspectMask = VkImageAspectFlags.Color,
                    BaseMipLevel = 0,
                    LevelCount = 1,
                    BaseArrayLayer = 0,
                    LayerCount = 1,
                },
            };
            VkImageView view = default;
            vk.CreateImageView(device, &viewInfo, null, &view).EnsureSuccess("vkCreateImageView");
            views[i] = view;
            layouts[i] = VkImageLayout.Undefined;

            var semInfo = new VkSemaphoreCreateInfo();
            VkSemaphore sem = default;
            vk.CreateSemaphore(device, &semInfo, null, &sem).EnsureSuccess("vkCreateSemaphore");
            semaphores[i] = sem;
        }

        var depthImages = new VulkanImage[framesInFlight];
        var depthViews = new VkImageView[framesInFlight];

        for (var i = 0; i < framesInFlight; i++)
            (depthImages[i], depthViews[i]) = CreateDepthResources(extent, state.DepthFormat);

        state = state with
        {
            Swapchain = newSwapchain,
            ColorFormat = surfaceFormat.Format,
            Extent = extent,
            Images = images,
            ImageViews = views,
            ImageLayouts = layouts,
            RenderFinishedSemaphores = semaphores,
            DepthImages = depthImages,
            DepthImageViews = depthViews,
        };
    }

    private (VulkanImage Image, VkImageView View) CreateDepthResources(VkExtent2D extent, VkFormat depthFormat)
    {
        var imageInfo = new VkImageCreateInfo
        {
            ImageType = VkImageType.Vk2d,
            Format = depthFormat,
            Extent = new() { Width = Math.Max(1u, extent.Width), Height = Math.Max(1u, extent.Height), Depth = 1 },
            MipLevels = 1,
            ArrayLayers = 1,
            Samples = VkSampleCountFlags.Vk1,
            Tiling = VkImageTiling.Optimal,
            Usage = VkImageUsageFlags.DepthStencilAttachment,
            SharingMode = VkSharingMode.Exclusive,
            InitialLayout = VkImageLayout.Undefined,
        };
        VkImage handle = default;
        vk.CreateImage(device, &imageInfo, null, &handle).EnsureSuccess("vkCreateImage");

        VkMemoryRequirements req = default;
        vk.GetImageMemoryRequirements(device, handle, &req);
        var allocation = allocator.Allocate(req, VulkanMemoryUsage.GpuOnly, isOptimalImage: true);
        vk.BindImageMemory(device, handle, allocation.Memory, allocation.Offset).EnsureSuccess("vkBindImageMemory");

        var viewInfo = new VkImageViewCreateInfo
        {
            Image = handle,
            ViewType = VkImageViewType.Vk2d,
            Format = depthFormat,
            SubresourceRange = new()
            {
                AspectMask = VkImageAspectFlags.Depth,
                BaseMipLevel = 0,
                LevelCount = 1,
                BaseArrayLayer = 0,
                LayerCount = 1,
            },
        };
        VkImageView view = default;
        vk.CreateImageView(device, &viewInfo, null, &view).EnsureSuccess("vkCreateImageView");
        return (new(handle, allocation, depthFormat, imageInfo.Extent), view);
    }

    private void DestroyCurrent(bool destroySwapchain)
    {
        if (state.DepthImageViews != null)
        {
            foreach (var view in state.DepthImageViews)
            {
                if (!view.IsNull)
                    vk.DestroyImageView(device, view, null);
            }
        }

        if (state.DepthImages != null)
        {
            foreach (var depthImage in state.DepthImages)
            {
                if (!depthImage.IsNull)
                {
                    vk.DestroyImage(device, depthImage.Image, null);
                    allocator.Free(depthImage.Allocation);
                }
            }
        }

        if (state.ImageViews != null)
        {
            foreach (var view in state.ImageViews)
            {
                if (!view.IsNull)
                    vk.DestroyImageView(device, view, null);
            }
        }

        if (state.RenderFinishedSemaphores != null)
        {
            foreach (var sem in state.RenderFinishedSemaphores)
            {
                if (!sem.IsNull)
                    vk.DestroySemaphore(device, sem, null);
            }
        }

        if (destroySwapchain && !state.Swapchain.IsNull)
            vk.DestroySwapchainKHR(device, state.Swapchain, null);

        state.DepthImages = [];
        state.DepthImageViews = [];
        state.Images = [];
        state.ImageViews = [];
        state.ImageLayouts = [];
        state.RenderFinishedSemaphores = [];

        if (destroySwapchain)
            state.Swapchain = default;
    }

    private static VkSurfaceFormatKHR ChooseSurfaceFormat(Vk vk, VkPhysicalDevice physicalDevice, VkSurfaceKHR surface)
    {
        uint count = 0;
        vk.GetPhysicalDeviceSurfaceFormatsKHR(physicalDevice, surface, &count, null).EnsureSuccess("vkGetPhysicalDeviceSurfaceFormatsKHR");
        var formats = new VkSurfaceFormatKHR[count];

        fixed (VkSurfaceFormatKHR* pFormats = formats)
            vk.GetPhysicalDeviceSurfaceFormatsKHR(physicalDevice, surface, &count, pFormats).EnsureSuccess("vkGetPhysicalDeviceSurfaceFormatsKHR");

        // Prefer UNORM formats so 2D/UI/clear colors match OpenGL's default non-sRGB framebuffer directly.
        foreach (var fmt in formats)
        {
            if (fmt.Format is VkFormat.B8g8r8a8Unorm or VkFormat.R8g8b8a8Unorm && fmt.ColorSpace == VkColorSpaceKHR.SrgbNonlinearKhr)
                return fmt;
        }

        return formats[0];
    }

    private VkPresentModeKHR ChoosePresentMode(VSyncMode mode) => mode switch
    {
        VSyncMode.On => VkPresentModeKHR.FifoKhr,
        VSyncMode.Off => supportsImmediate
            ? VkPresentModeKHR.ImmediateKhr
            : (supportsMailbox ? VkPresentModeKHR.MailboxKhr : VkPresentModeKHR.FifoKhr),
        _ => VkPresentModeKHR.FifoKhr,
    };

    private static void QueryPresentModeSupport(
        Vk vk,
        VkPhysicalDevice physicalDevice,
        VkSurfaceKHR surface,
        out bool immediate,
        out bool mailbox)
    {
        uint count = 0;
        vk.GetPhysicalDeviceSurfacePresentModesKHR(physicalDevice, surface, &count, null).EnsureSuccess("vkGetPhysicalDeviceSurfacePresentModesKHR");
        var modes = new VkPresentModeKHR[count];

        fixed (VkPresentModeKHR* pModes = modes)
            vk.GetPhysicalDeviceSurfacePresentModesKHR(physicalDevice, surface, &count, pModes).EnsureSuccess("vkGetPhysicalDeviceSurfacePresentModesKHR");

        immediate = modes.Contains(VkPresentModeKHR.ImmediateKhr);
        mailbox = modes.Contains(VkPresentModeKHR.MailboxKhr);
    }

    private static VkExtent2D ChooseExtent(VkSurfaceCapabilitiesKHR caps, Vec2u requestedSize)
    {
        if (caps.CurrentExtent.Width != uint.MaxValue)
            return caps.CurrentExtent;

        return new()
        {
            Width = Math.Clamp(requestedSize.X, caps.MinImageExtent.Width, caps.MaxImageExtent.Width),
            Height = Math.Clamp(requestedSize.Y, caps.MinImageExtent.Height, caps.MaxImageExtent.Height),
        };
    }

    private static VkCompositeAlphaFlagsKHR ChooseCompositeAlpha(VkSurfaceCapabilitiesKHR caps)
    {
        if ((caps.SupportedCompositeAlpha & VkCompositeAlphaFlagsKHR.OpaqueKhr) != 0)
            return VkCompositeAlphaFlagsKHR.OpaqueKhr;

        if ((caps.SupportedCompositeAlpha & VkCompositeAlphaFlagsKHR.InheritKhr) != 0)
            return VkCompositeAlphaFlagsKHR.InheritKhr;

        return VkCompositeAlphaFlagsKHR.OpaqueKhr;
    }

    private static VkFormat SelectDepthFormat(Vk vk, VkPhysicalDevice physicalDevice)
    {
        ReadOnlySpan<VkFormat> candidates = [VkFormat.D32Sfloat, VkFormat.D24UnormS8Uint, VkFormat.D16Unorm];

        foreach (var candidate in candidates)
        {
            VkFormatProperties props = default;
            vk.GetPhysicalDeviceFormatProperties(physicalDevice, candidate, &props);

            if ((props.OptimalTilingFeatures & VkFormatFeatureFlags.DepthStencilAttachment) != 0)
                return candidate;
        }

        return VkFormat.D32Sfloat;
    }

    private struct SwapchainState
    {
        internal VkSwapchainKHR Swapchain;
        internal VkFormat ColorFormat;
        internal VkFormat DepthFormat;
        internal VkExtent2D Extent;
        internal VkImage[] Images;
        internal VkImageView[] ImageViews;
        internal VkImageLayout[] ImageLayouts;
        internal VkSemaphore[] RenderFinishedSemaphores;
        internal VulkanImage[] DepthImages;
        internal VkImageView[] DepthImageViews;
    }
}
