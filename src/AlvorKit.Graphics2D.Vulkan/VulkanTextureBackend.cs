namespace AlvorKit;

/// <summary>Vulkan image, view, and sampler backing an API-agnostic <see cref="Texture"/>.</summary>
public unsafe class VulkanTextureBackend : ITextureBackend
{
    private readonly VkLayer layer;
    private readonly VulkanImmediateSubmitter submitter;
    private readonly Vec2u size;
    private VulkanImage image;
    private VkImageView imageView;
    private VkSampler sampler;
    private SamplingState sampling;
    private bool disposed;

    /// <summary>Gets the backing Vulkan image handle.</summary>
    public VkImage Image => image.Image;

    /// <summary>Gets the backing Vulkan image view handle.</summary>
    public VkImageView ImageView => imageView;

    /// <summary>Gets the backing Vulkan sampler handle.</summary>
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
        sampler = CreateSampler(sampling);
    }

    /// <inheritdoc />
    public void SetSampling(TextureFilter minFilter, TextureFilter magFilter, TextureWrap wrapS, TextureWrap wrapT)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        var next = new SamplingState(minFilter, magFilter, wrapS, wrapT, sampling.MipLevels);

        if (next == sampling)
            return;

        sampling = next;
        layer.Retire(sampler);
        sampler = CreateSampler(sampling);
    }

    /// <inheritdoc />
    public void Upload(ReadOnlySpan<byte> rgbaBytes, bool generateMipmaps)
    {
        ObjectDisposedException.ThrowIf(disposed, this);

        var desiredMips = generateMipmaps ? ComputeMipLevels(size) : 1u;

        if (desiredMips != sampling.MipLevels)
        {
            layer.Retire(imageView);
            layer.Retire(image);
            AllocateImageAndView(desiredMips);
            sampling = sampling with { MipLevels = desiredMips };
            layer.Retire(sampler);
            sampler = CreateSampler(sampling);
        }

        if (rgbaBytes.Length == 0)
        {
            ClearToZeroAndTransition();
            return;
        }

        var staging = CreateStagingBuffer(rgbaBytes);

        try
        {
            var vk = layer.Vk;
            var img = image.Image;
            var mipCount = sampling.MipLevels;

            submitter.Submit(cmd =>
            {
                VulkanImmediateSubmitter.TransitionImageLayout(
                    vk,
                    cmd,
                    img,
                    VkImageLayout.Undefined,
                    VkImageLayout.TransferDstOptimal,
                    mipCount,
                    VkImageAspectFlags.Color);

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
                    ImageExtent = new() { Width = size.X, Height = size.Y, Depth = 1 },
                };
                vk.CmdCopyBufferToImage(cmd, staging.Buffer, img, VkImageLayout.TransferDstOptimal, 1, &copy);

                if (mipCount > 1)
                    GenerateMipmaps(vk, cmd, img, size, mipCount);
                else
                    VulkanImmediateSubmitter.TransitionImageLayout(
                        vk,
                        cmd,
                        img,
                        VkImageLayout.TransferDstOptimal,
                        VkImageLayout.ShaderReadOnlyOptimal,
                        1,
                        VkImageAspectFlags.Color);
            });
        }
        finally
        {
            DestroyStagingBufferNow(staging);
        }
    }

    /// <inheritdoc />
    public void UploadRegion(Vec2u origin, Vec2u regionSize, ReadOnlySpan<byte> rgbaBytes)
    {
        ObjectDisposedException.ThrowIf(disposed, this);

        if (regionSize.X == 0 || regionSize.Y == 0)
            return;

        var staging = CreateStagingBuffer(rgbaBytes);

        try
        {
            var vk = layer.Vk;
            var img = image.Image;

            submitter.Submit(cmd =>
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
                    ImageSubresource = new()
                    {
                        AspectMask = VkImageAspectFlags.Color,
                        MipLevel = 0,
                        BaseArrayLayer = 0,
                        LayerCount = 1,
                    },
                    ImageOffset = new() { X = (int)origin.X, Y = (int)origin.Y, Z = 0 },
                    ImageExtent = new() { Width = regionSize.X, Height = regionSize.Y, Depth = 1 },
                };
                vk.CmdCopyBufferToImage(cmd, staging.Buffer, img, VkImageLayout.TransferDstOptimal, 1, &copy);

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
        finally
        {
            DestroyStagingBufferNow(staging);
        }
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

    private VkSampler CreateSampler(SamplingState state)
    {
        var info = new VkSamplerCreateInfo
        {
            MinFilter = ToVkFilter(state.MinFilter),
            MagFilter = ToVkFilter(state.MagFilter),
            MipmapMode = ToVkMipmapMode(state.MinFilter),
            AddressModeU = ToVkAddressMode(state.WrapS),
            AddressModeV = ToVkAddressMode(state.WrapT),
            AddressModeW = VkSamplerAddressMode.ClampToEdge,
            MinLod = 0f,
            MaxLod = state.MipLevels > 1 ? state.MipLevels : 0f,
            BorderColor = VkBorderColor.FloatTransparentBlack,
        };
        return layer.CreateSampler(in info);
    }

    private VulkanBuffer CreateStagingBuffer(ReadOnlySpan<byte> data)
    {
        var info = new VkBufferCreateInfo
        {
            Size = (ulong)data.Length,
            Usage = VkBufferUsageFlags.TransferSrc,
            SharingMode = VkSharingMode.Exclusive,
        };
        VkBuffer handle = default;
        layer.Vk.CreateBuffer(layer.Device, &info, null, &handle).EnsureSuccess("vkCreateBuffer");

        VkMemoryRequirements req = default;
        layer.Vk.GetBufferMemoryRequirements(layer.Device, handle, &req);
        var allocation = layer.Allocator.Allocate(req, VulkanMemoryUsage.CpuToGpu, isOptimalImage: false);
        layer.Vk.BindBufferMemory(layer.Device, handle, allocation.Memory, allocation.Offset).EnsureSuccess("vkBindBufferMemory");

        data.CopyTo(new Span<byte>((void*)allocation.MappedPointer, data.Length));
        return new(handle, allocation, (ulong)data.Length);
    }

    private void DestroyStagingBufferNow(VulkanBuffer staging)
    {
        layer.Vk.DestroyBuffer(layer.Device, staging.Buffer, null);
        layer.Allocator.Free(staging.Allocation);
    }

    private static void GenerateMipmaps(Vk vk, VkCommandBuffer cmd, VkImage img, Vec2u baseSize, uint mipLevels)
    {
        var mipWidth = (int)baseSize.X;
        var mipHeight = (int)baseSize.Y;

        for (uint level = 1; level < mipLevels; level++)
        {
            VulkanImmediateSubmitter.TransitionImageLayoutRange(
                vk,
                cmd,
                img,
                VkImageLayout.TransferDstOptimal,
                VkImageLayout.TransferSrcOptimal,
                level - 1,
                1,
                VkImageAspectFlags.Color);

            var nextWidth = Math.Max(1, mipWidth / 2);
            var nextHeight = Math.Max(1, mipHeight / 2);

            var blit = new VkImageBlit
            {
                SrcSubresource = new() { AspectMask = VkImageAspectFlags.Color, MipLevel = level - 1, BaseArrayLayer = 0, LayerCount = 1 },
                DstSubresource = new() { AspectMask = VkImageAspectFlags.Color, MipLevel = level, BaseArrayLayer = 0, LayerCount = 1 },
            };
            blit.SrcOffsets[0] = new() { X = 0, Y = 0, Z = 0 };
            blit.SrcOffsets[1] = new() { X = mipWidth, Y = mipHeight, Z = 1 };
            blit.DstOffsets[0] = new() { X = 0, Y = 0, Z = 0 };
            blit.DstOffsets[1] = new() { X = nextWidth, Y = nextHeight, Z = 1 };

            vk.CmdBlitImage(
                cmd,
                img,
                VkImageLayout.TransferSrcOptimal,
                img,
                VkImageLayout.TransferDstOptimal,
                1,
                &blit,
                VkFilter.Linear);

            VulkanImmediateSubmitter.TransitionImageLayoutRange(
                vk,
                cmd,
                img,
                VkImageLayout.TransferSrcOptimal,
                VkImageLayout.ShaderReadOnlyOptimal,
                level - 1,
                1,
                VkImageAspectFlags.Color);

            mipWidth = nextWidth;
            mipHeight = nextHeight;
        }

        VulkanImmediateSubmitter.TransitionImageLayoutRange(
            vk,
            cmd,
            img,
            VkImageLayout.TransferDstOptimal,
            VkImageLayout.ShaderReadOnlyOptimal,
            mipLevels - 1,
            1,
            VkImageAspectFlags.Color);
    }

    private static uint ComputeMipLevels(Vec2u dimensions) =>
        (uint)Math.Floor(Math.Log2(Math.Max(1u, Math.Max(dimensions.X, dimensions.Y)))) + 1u;

    private static VkFilter ToVkFilter(TextureFilter filter) => filter switch
    {
        TextureFilter.Nearest or TextureFilter.NearestMipmapNearest or TextureFilter.NearestMipmapLinear => VkFilter.Nearest,
        _ => VkFilter.Linear,
    };

    private static VkSamplerMipmapMode ToVkMipmapMode(TextureFilter filter) => filter switch
    {
        TextureFilter.Nearest or TextureFilter.NearestMipmapNearest or TextureFilter.LinearMipmapNearest => VkSamplerMipmapMode.Nearest,
        _ => VkSamplerMipmapMode.Linear,
    };

    private static VkSamplerAddressMode ToVkAddressMode(TextureWrap wrap) => wrap switch
    {
        TextureWrap.ClampToEdge => VkSamplerAddressMode.ClampToEdge,
        TextureWrap.Repeat => VkSamplerAddressMode.Repeat,
        TextureWrap.MirroredRepeat => VkSamplerAddressMode.MirroredRepeat,
        _ => VkSamplerAddressMode.ClampToEdge,
    };

    private readonly record struct SamplingState(
        TextureFilter MinFilter,
        TextureFilter MagFilter,
        TextureWrap WrapS,
        TextureWrap WrapT,
        uint MipLevels);
}
