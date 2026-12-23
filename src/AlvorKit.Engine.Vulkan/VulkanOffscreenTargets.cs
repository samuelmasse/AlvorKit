namespace AlvorKit;

/// <summary>
/// Manages per-frame-in-flight offscreen Vulkan color, depth, and host-cached readback staging resources
/// so headless rendering captures directly from GPU memory without WSI swapchain acquire or presentation.
/// </summary>
internal unsafe class VulkanOffscreenTargets(
    Vk vk,
    VkDevice device,
    VulkanMemoryAllocator allocator,
    int framesInFlight) : IDisposable
{
    private readonly int slotCount = Math.Max(1, framesInFlight);
    private OffscreenSlot[]? slots;
    private VkExtent2D extent;
    private VkFormat colorFormat;
    private VkFormat depthFormat;
    private int byteCount;
    private bool disposed;

    internal VkExtent2D Extent => extent;
    internal int ByteCount => byteCount;
    internal bool IsInitialized => slots != null;

    internal void Ensure(Vec2u requestedSize, VkFormat targetColorFormat, VkFormat targetDepthFormat)
    {
        var target = new VkExtent2D
        {
            Width = Math.Max(1u, requestedSize.X),
            Height = Math.Max(1u, requestedSize.Y),
        };

        if (slots != null
            && extent.Width == target.Width
            && extent.Height == target.Height
            && colorFormat == targetColorFormat
            && depthFormat == targetDepthFormat)
        {
            return;
        }

        vk.DeviceWaitIdle(device).EnsureSuccess("vkDeviceWaitIdle");
        Release();

        extent = target;
        colorFormat = targetColorFormat;
        depthFormat = targetDepthFormat;
        byteCount = (int)(target.Width * target.Height * 4u);

        var created = new OffscreenSlot[slotCount];

        for (var i = 0; i < slotCount; i++)
        {
            var (colorImage, colorView) = CreateImageAndView(
                target,
                targetColorFormat,
                VkImageUsageFlags.ColorAttachment | VkImageUsageFlags.TransferSrc | VkImageUsageFlags.TransferDst,
                VkImageAspectFlags.Color);
            var (depthImage, depthView) = CreateImageAndView(
                target,
                targetDepthFormat,
                VkImageUsageFlags.DepthStencilAttachment,
                VkImageAspectFlags.Depth);
            var readback = CreateReadbackBuffer((ulong)byteCount);
            created[i] = new()
            {
                ColorImage = colorImage,
                ColorView = colorView,
                ColorLayout = VkImageLayout.Undefined,
                DepthImage = depthImage,
                DepthView = depthView,
                ReadbackBuffer = readback,
            };
        }

        slots = created;
    }

    internal VkImage GetColorImage(int slot) => slots![slot].ColorImage.Image;
    internal VkImageView GetColorView(int slot) => slots![slot].ColorView;
    internal VkImageLayout GetColorLayout(int slot) => slots![slot].ColorLayout;
    internal void SetColorLayout(int slot, VkImageLayout layout) => slots![slot].ColorLayout = layout;
    internal VkImage GetDepthImage(int slot) => slots![slot].DepthImage.Image;
    internal VkImageView GetDepthView(int slot) => slots![slot].DepthView;
    internal VulkanBuffer GetReadbackBuffer(int slot) => slots![slot].ReadbackBuffer;

    public void Dispose()
    {
        if (disposed)
            return;

        disposed = true;
        Release();
    }

    private void Release()
    {
        if (slots == null)
            return;

        for (var i = 0; i < slots.Length; i++)
        {
            var s = slots[i];

            if (!s.ReadbackBuffer.IsNull)
            {
                vk.DestroyBuffer(device, s.ReadbackBuffer.Buffer, null);
                allocator.Free(s.ReadbackBuffer.Allocation);
            }

            if (!s.DepthView.IsNull)
                vk.DestroyImageView(device, s.DepthView, null);

            if (!s.DepthImage.IsNull)
            {
                vk.DestroyImage(device, s.DepthImage.Image, null);
                allocator.Free(s.DepthImage.Allocation);
            }

            if (!s.ColorView.IsNull)
                vk.DestroyImageView(device, s.ColorView, null);

            if (!s.ColorImage.IsNull)
            {
                vk.DestroyImage(device, s.ColorImage.Image, null);
                allocator.Free(s.ColorImage.Allocation);
            }
        }

        slots = null;
    }

    private (VulkanImage Image, VkImageView View) CreateImageAndView(
        VkExtent2D target,
        VkFormat format,
        VkImageUsageFlags usage,
        VkImageAspectFlags aspect)
    {
        var imageInfo = new VkImageCreateInfo
        {
            ImageType = VkImageType.Vk2d,
            Format = format,
            Extent = new() { Width = target.Width, Height = target.Height, Depth = 1 },
            MipLevels = 1,
            ArrayLayers = 1,
            Samples = VkSampleCountFlags.Vk1,
            Tiling = VkImageTiling.Optimal,
            Usage = usage,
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
            Format = format,
            SubresourceRange = new()
            {
                AspectMask = aspect,
                BaseMipLevel = 0,
                LevelCount = 1,
                BaseArrayLayer = 0,
                LayerCount = 1,
            },
        };
        VkImageView view = default;
        vk.CreateImageView(device, &viewInfo, null, &view).EnsureSuccess("vkCreateImageView");
        return (new(handle, allocation, format, imageInfo.Extent), view);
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
        vk.CreateBuffer(device, &info, null, &handle).EnsureSuccess("vkCreateBuffer");

        VkMemoryRequirements req = default;
        vk.GetBufferMemoryRequirements(device, handle, &req);
        var allocation = allocator.Allocate(req, VulkanMemoryUsage.GpuToCpu, isOptimalImage: false);
        vk.BindBufferMemory(device, handle, allocation.Memory, allocation.Offset).EnsureSuccess("vkBindBufferMemory");
        return new(handle, allocation, size);
    }

    private struct OffscreenSlot
    {
        internal VulkanImage ColorImage;
        internal VkImageView ColorView;
        internal VkImageLayout ColorLayout;
        internal VulkanImage DepthImage;
        internal VkImageView DepthView;
        internal VulkanBuffer ReadbackBuffer;
    }
}
