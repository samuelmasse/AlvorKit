namespace AlvorKit;

/// <summary>Vulkan image, view, and sampler backing an API-agnostic <see cref="Texture"/>.</summary>
public unsafe class VulkanTextureBackend : IVulkanSampledTexture
{
    private readonly VkLayer layer;
    private readonly VulkanImmediateSubmitter submitter;
    private readonly Vec2u size;
    private VulkanImage image;
    private VkImageView imageView;
    private VkSampler sampler;
    private VulkanSamplingState sampling;
    private bool disposed;

    /// <summary>Gets the backing Vulkan image handle.</summary>
    public VkImage Image => image.Image;
    /// <inheritdoc />
    public VkImageView ImageView => imageView;
    /// <inheritdoc />
    public VkSampler Sampler => sampler;
    /// <summary>Gets the allocated mipmap level count for this texture.</summary>
    public uint MipLevels => sampling.MipLevels;
    /// <inheritdoc />
    public Vec2u Size => size;
    /// <inheritdoc />
    public TextureOrigin Origin => TextureOrigin.TopLeft;

    /// <summary>Allocates an empty RGBA8 Vulkan 2D texture cleared to transparent black in shader-read layout.</summary>
    public VulkanTextureBackend(VkLayer layer, VulkanImmediateSubmitter submitter, Vec2u size)
    {
        this.layer = layer;
        this.submitter = submitter;
        this.size = size;
        sampling = new(TextureFilter.Linear, TextureFilter.Linear, TextureWrap.ClampToEdge, TextureWrap.ClampToEdge, 1u);

        AllocateImageAndView(1u);
        ClearToZeroAndTransition();
        sampler = VulkanTextureSampler.Create(layer, sampling);
    }

    /// <inheritdoc />
    public void SetSampling(TextureFilter minFilter, TextureFilter magFilter, TextureWrap wrapS, TextureWrap wrapT)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        var next = new VulkanSamplingState(minFilter, magFilter, wrapS, wrapT, sampling.MipLevels);

        if (next == sampling)
            return;

        sampling = next;
        layer.Retire(sampler);
        sampler = VulkanTextureSampler.Create(layer, sampling);
    }

    /// <inheritdoc />
    public void Upload(ReadOnlySpan<byte> rgbaBytes, bool generateMipmaps)
    {
        ObjectDisposedException.ThrowIf(disposed, this);

        var desiredMips = generateMipmaps ? VulkanTextureMipmaps.ComputeLevels(size) : 1u;

        if (desiredMips != sampling.MipLevels)
        {
            layer.Retire(imageView);
            layer.Retire(image);
            AllocateImageAndView(desiredMips);
            sampling = sampling with { MipLevels = desiredMips };
            layer.Retire(sampler);
            sampler = VulkanTextureSampler.Create(layer, sampling);
        }

        if (rgbaBytes.Length == 0)
        {
            ClearToZeroAndTransition();
            return;
        }

        var vk = layer.Vk;
        var img = image.Image;
        var mipCount = sampling.MipLevels;
        var extent = size;

        submitter.SubmitWithStaging(rgbaBytes, (cmd, stagingBuffer) =>
        {
            VulkanImmediateSubmitter.TransitionImageLayout(
                vk, cmd, img, VkImageLayout.Undefined, VkImageLayout.TransferDstOptimal, mipCount, VkImageAspectFlags.Color);

            var copy = new VkBufferImageCopy
            {
                BufferOffset = 0,
                BufferRowLength = 0,
                BufferImageHeight = 0,
                ImageSubresource = new() { AspectMask = VkImageAspectFlags.Color, MipLevel = 0, BaseArrayLayer = 0, LayerCount = 1 },
                ImageOffset = default,
                ImageExtent = new() { Width = extent.X, Height = extent.Y, Depth = 1 },
            };
            vk.CmdCopyBufferToImage(cmd, stagingBuffer, img, VkImageLayout.TransferDstOptimal, 1, &copy);

            if (mipCount > 1)
                VulkanTextureMipmaps.Generate(vk, cmd, img, extent, mipCount);
            else
            {
                VulkanImmediateSubmitter.TransitionImageLayout(
                    vk, cmd, img, VkImageLayout.TransferDstOptimal, VkImageLayout.ShaderReadOnlyOptimal, 1, VkImageAspectFlags.Color);
            }
        });
    }

    /// <inheritdoc />
    public void UploadRegion(Vec2u origin, Vec2u regionSize, ReadOnlySpan<byte> rgbaBytes)
    {
        ObjectDisposedException.ThrowIf(disposed, this);

        if (regionSize.X == 0 || regionSize.Y == 0)
            return;

        var vk = layer.Vk;
        var img = image.Image;

        submitter.SubmitWithStaging(rgbaBytes, (cmd, stagingBuffer) =>
        {
            VulkanImmediateSubmitter.TransitionImageLayoutRange(
                vk,
                cmd,
                img,
                VkImageLayout.ShaderReadOnlyOptimal,
                VkImageLayout.TransferDstOptimal,
                0,
                1,
                VkImageAspectFlags.Color);

            var copy = new VkBufferImageCopy
            {
                BufferOffset = 0,
                BufferRowLength = 0,
                BufferImageHeight = 0,
                ImageSubresource = new() { AspectMask = VkImageAspectFlags.Color, MipLevel = 0, BaseArrayLayer = 0, LayerCount = 1 },
                ImageOffset = new() { X = (int)origin.X, Y = (int)origin.Y, Z = 0 },
                ImageExtent = new() { Width = regionSize.X, Height = regionSize.Y, Depth = 1 },
            };
            vk.CmdCopyBufferToImage(cmd, stagingBuffer, img, VkImageLayout.TransferDstOptimal, 1, &copy);

            VulkanImmediateSubmitter.TransitionImageLayoutRange(
                vk,
                cmd,
                img,
                VkImageLayout.TransferDstOptimal,
                VkImageLayout.ShaderReadOnlyOptimal,
                0,
                1,
                VkImageAspectFlags.Color);
        });
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (disposed)
            return;

        disposed = true;
        layer.Retire(sampler);
        layer.Retire(imageView);
        layer.Retire(image);
    }

    private void AllocateImageAndView(uint mipLevels)
    {
        var imageInfo = new VkImageCreateInfo
        {
            ImageType = VkImageType.Vk2d,
            Format = VkFormat.R8g8b8a8Unorm,
            Extent = new() { Width = Math.Max(1u, size.X), Height = Math.Max(1u, size.Y), Depth = 1 },
            MipLevels = mipLevels,
            ArrayLayers = 1,
            Samples = VkSampleCountFlags.Vk1,
            Tiling = VkImageTiling.Optimal,
            Usage = VkImageUsageFlags.TransferSrc | VkImageUsageFlags.TransferDst | VkImageUsageFlags.Sampled,
            SharingMode = VkSharingMode.Exclusive,
            InitialLayout = VkImageLayout.Undefined,
        };
        image = layer.CreateImage(in imageInfo, VulkanMemoryUsage.GpuOnly);

        var viewInfo = new VkImageViewCreateInfo
        {
            Image = image.Image,
            ViewType = VkImageViewType.Vk2d,
            Format = VkFormat.R8g8b8a8Unorm,
            SubresourceRange = new()
            {
                AspectMask = VkImageAspectFlags.Color,
                BaseMipLevel = 0,
                LevelCount = mipLevels,
                BaseArrayLayer = 0,
                LayerCount = 1,
            },
        };
        imageView = layer.CreateImageView(in viewInfo);
    }

    private void ClearToZeroAndTransition()
    {
        var vk = layer.Vk;
        var img = image.Image;
        var mips = sampling.MipLevels;

        submitter.Submit(cmd =>
        {
            VulkanImmediateSubmitter.TransitionImageLayout(
                vk,
                cmd,
                img,
                VkImageLayout.Undefined,
                VkImageLayout.TransferDstOptimal,
                mips,
                VkImageAspectFlags.Color);

            var clearColor = default(VkClearColorValue);
            var range = new VkImageSubresourceRange
            {
                AspectMask = VkImageAspectFlags.Color,
                BaseMipLevel = 0,
                LevelCount = mips,
                BaseArrayLayer = 0,
                LayerCount = 1,
            };
            vk.CmdClearColorImage(cmd, img, VkImageLayout.TransferDstOptimal, &clearColor, 1, &range);

            VulkanImmediateSubmitter.TransitionImageLayout(
                vk,
                cmd,
                img,
                VkImageLayout.TransferDstOptimal,
                VkImageLayout.ShaderReadOnlyOptimal,
                mips,
                VkImageAspectFlags.Color);
        });
    }
}
