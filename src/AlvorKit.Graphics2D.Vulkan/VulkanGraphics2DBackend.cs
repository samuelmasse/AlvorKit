namespace AlvorKit;

/// <summary>Vulkan 1.3 dynamic-rendering implementation of <see cref="IGraphics2DBackend"/> using build-time compiled SPIR-V.</summary>
public unsafe class VulkanGraphics2DBackend : IGraphics2DBackend
{
    private const int TextureSlots = 16;
    private const int InitialVertexCapacity = 4096;
    private const uint DescriptorSetsPerFrame = 512;
    private const string SpriteBatchShaderResource = "Shaders/SpriteBatch.spv";

    private readonly VkLayer layer;
    private readonly VulkanImmediateSubmitter submitter;
    private readonly VulkanTextureStaging staging;
    private readonly IVulkanRenderTargetProvider renderTarget;
    private readonly VulkanTextureBackend fallbackTexture;
    private readonly PipelineResources pipeline;
    private readonly FrameBuffers[] frames;
    private QuadIndices indices;
    private int currentFrame;
    private bool disposed;

    /// <inheritdoc />
    public int MaxTextureSlots => TextureSlots;

    /// <summary>Creates a Vulkan 2D rendering backend backed by the precompiled embedded sprite batch SPIR-V module.</summary>
    public VulkanGraphics2DBackend(
        VkLayer parentLayer,
        VulkanImmediateSubmitter submitter,
        IVulkanRenderTargetProvider renderTarget,
        int framesInFlight)
    {
        layer = new(parentLayer);
        this.submitter = submitter;
        staging = new(layer);
        this.renderTarget = renderTarget;

        fallbackTexture = new(layer, submitter, staging, (1u, 1u));
        ReadOnlySpan<byte> white = [255, 255, 255, 255];
        fallbackTexture.Upload(white, generateMipmaps: false);

        pipeline = CreatePipeline(layer, renderTarget.ColorFormat);
        frames = new FrameBuffers[framesInFlight];

        for (var i = 0; i < framesInFlight; i++)
            frames[i] = CreateFrameBuffers(layer, InitialVertexCapacity);

        EnsureIndexCapacity(InitialVertexCapacity);
    }

    /// <summary>Resets per-frame vertex upload cursors and descriptor pools once <paramref name="frameIndex"/>'s GPU fence completes.</summary>
    public void BeginFrame(int frameIndex)
    {
        currentFrame = ((frameIndex % frames.Length) + frames.Length) % frames.Length;
        var frame = frames[currentFrame];
        frame.VertexCursor = 0;
        layer.Vk.ResetDescriptorPool(layer.Device, frame.DescriptorPool, VkDescriptorPoolResetFlags.None).EnsureSuccess("vkResetDescriptorPool");
    }

    /// <inheritdoc />
    public ITextureBackend CreateTexture(Vec2u size) => new VulkanTextureBackend(layer, submitter, staging, size);

    /// <inheritdoc />
    public void CopyTextureRegions(ITextureBackend source, ITextureBackend destination, ReadOnlySpan<TextureCopyRegion> regions)
    {
        if (regions.Length == 0)
            return;

        var vkSource = RequireTexture(source);
        var vkDestination = RequireTexture(destination);
        var copies = new VkImageCopy[regions.Length];

        for (var i = 0; i < regions.Length; i++)
        {
            var r = regions[i];
            copies[i] = new()
            {
                SrcSubresource = new() { AspectMask = VkImageAspectFlags.Color, MipLevel = 0, BaseArrayLayer = 0, LayerCount = 1 },
                SrcOffset = new() { X = (int)r.SourceOrigin.X, Y = (int)r.SourceOrigin.Y, Z = 0 },
                DstSubresource = new() { AspectMask = VkImageAspectFlags.Color, MipLevel = 0, BaseArrayLayer = 0, LayerCount = 1 },
                DstOffset = new() { X = (int)r.DestinationOrigin.X, Y = (int)r.DestinationOrigin.Y, Z = 0 },
                Extent = new() { Width = r.Size.X, Height = r.Size.Y, Depth = 1 },
            };
        }

        var vk = layer.Vk;
        var srcImg = vkSource.Image;
        var dstImg = vkDestination.Image;
        var dstMips = vkDestination.MipLevels;

        submitter.Submit(cmd =>
        {
            VulkanImmediateSubmitter.TransitionImageLayoutRange(
                vk,
                cmd,
                srcImg,
                VkImageLayout.ShaderReadOnlyOptimal,
                VkImageLayout.TransferSrcOptimal,
                0,
                1,
                VkImageAspectFlags.Color);

            VulkanImmediateSubmitter.TransitionImageLayout(
                vk,
                cmd,
                dstImg,
                VkImageLayout.Undefined,
                VkImageLayout.TransferDstOptimal,
                dstMips,
                VkImageAspectFlags.Color);

            var clearColor = default(VkClearColorValue);
            var range = new VkImageSubresourceRange
            {
                AspectMask = VkImageAspectFlags.Color,
                BaseMipLevel = 0,
                LevelCount = dstMips,
                BaseArrayLayer = 0,
                LayerCount = 1,
            };
            vk.CmdClearColorImage(cmd, dstImg, VkImageLayout.TransferDstOptimal, &clearColor, 1, &range);

            fixed (VkImageCopy* pCopies = copies)
                vk.CmdCopyImage(cmd, srcImg, VkImageLayout.TransferSrcOptimal, dstImg, VkImageLayout.TransferDstOptimal, (uint)copies.Length, pCopies);

            VulkanImmediateSubmitter.TransitionImageLayoutRange(
                vk,
                cmd,
                srcImg,
                VkImageLayout.TransferSrcOptimal,
                VkImageLayout.ShaderReadOnlyOptimal,
                0,
                1,
                VkImageAspectFlags.Color);

            VulkanImmediateSubmitter.TransitionImageLayout(
                vk,
                cmd,
                dstImg,
                VkImageLayout.TransferDstOptimal,
                VkImageLayout.ShaderReadOnlyOptimal,
                dstMips,
                VkImageAspectFlags.Color);
        });
    }

    /// <inheritdoc />
    public void Flush(
        ReadOnlySpan<SpriteBatchVertex> vertices,
        ReadOnlySpan<SpriteBatchSection> sections,
        ReadOnlySpan<Texture> textures,
        Box2 viewport,
        Vec2 canvasSize)
    {
        if (vertices.Length == 0 || sections.Length == 0)
            return;

        var extent = renderTarget.Extent;

        if (extent.Width == 0 || extent.Height == 0)
            return;

        var frame = frames[currentFrame];
        var baseVertex = frame.VertexCursor;
        var neededVertices = baseVertex + vertices.Length;
        EnsureVertexCapacity(frame, neededVertices);
        EnsureIndexCapacity(vertices.Length);

        var destBytes = new Span<byte>(
            (byte*)frame.VertexBuffer.MappedPointer + (baseVertex * SpriteBatchVertex.Size),
            vertices.Length * SpriteBatchVertex.Size);
        MemoryMarshal.AsBytes(vertices).CopyTo(destBytes);
        frame.VertexCursor = neededVertices;

        var vk = layer.Vk;
        var cmd = renderTarget.CommandBuffer;
        renderTarget.EnsureColorAttachmentLayout();

        var clearValue = new VkClearValue();
        clearValue.Color.Float32[3] = 1f;
        var colorAttachment = new VkRenderingAttachmentInfo
        {
            ImageView = renderTarget.ColorImageView,
            ImageLayout = VkImageLayout.ColorAttachmentOptimal,
            LoadOp = renderTarget.HasRenderedTarget ? VkAttachmentLoadOp.Load : VkAttachmentLoadOp.Clear,
            StoreOp = VkAttachmentStoreOp.Store,
            ClearValue = clearValue,
        };
        var renderingInfo = new VkRenderingInfo
        {
            RenderArea = new() { Offset = default, Extent = extent },
            LayerCount = 1,
            ColorAttachmentCount = 1,
            PColorAttachments = &colorAttachment,
        };

        vk.CmdBeginRendering(cmd, &renderingInfo);

        var vpX = MathF.Round(viewport.Min.X);
        var vpY = MathF.Round(viewport.Min.Y);
        var vpW = MathF.Max(1f, MathF.Round(viewport.Size.X));
        var vpH = MathF.Max(1f, MathF.Round(viewport.Size.Y));

        // Negative viewport height keeps clip-space +Y pointing up and CCW winding identical to OpenGL.
        var vkViewport = new VkViewport
        {
            X = vpX,
            Y = vpY + vpH,
            Width = vpW,
            Height = -vpH,
            MinDepth = 0f,
            MaxDepth = 1f,
        };
        vk.CmdSetViewport(cmd, 0, 1, &vkViewport);

        var scissorX = Math.Clamp((int)vpX, 0, (int)extent.Width);
        var scissorY = Math.Clamp((int)vpY, 0, (int)extent.Height);
        var scissorW = (uint)Math.Clamp((int)vpW, 0, (int)extent.Width - scissorX);
        var scissorH = (uint)Math.Clamp((int)vpH, 0, (int)extent.Height - scissorY);
        var scissor = new VkRect2D
        {
            Offset = new() { X = scissorX, Y = scissorY },
            Extent = new() { Width = scissorW, Height = scissorH },
        };
        vk.CmdSetScissor(cmd, 0, 1, &scissor);

        vk.CmdBindPipeline(cmd, VkPipelineBindPoint.Graphics, pipeline.Pipeline);
        var vb = frame.VertexBuffer.Buffer;
        ulong vbOffset = 0;
        vk.CmdBindVertexBuffers(cmd, 0, 1, &vb, &vbOffset);
        vk.CmdBindIndexBuffer(cmd, indices.Buffer.Buffer, 0, VkIndexType.Uint32);

        var vertexOffset = 0;
        Span<VkDescriptorImageInfo> imageInfos = stackalloc VkDescriptorImageInfo[TextureSlots];

        for (var i = 0; i < sections.Length; i++)
        {
            var section = sections[i];
            var sectionTextures = textures.Slice(section.TextureStart, section.TextureCount);
            var set = AllocateAndUpdateDescriptorSet(frame, sectionTextures, imageInfos);
            vk.CmdBindDescriptorSets(cmd, VkPipelineBindPoint.Graphics, pipeline.Layout, 0, 1, &set, 0, null);
            vk.CmdDrawIndexed(cmd, (uint)(section.Count / 4 * 6), 1, (uint)(vertexOffset / 4 * 6), baseVertex, 0);
            vertexOffset += section.Count;
        }

        vk.CmdEndRendering(cmd);
        renderTarget.MarkRendered();
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (disposed)
            return;

        disposed = true;
        fallbackTexture.Dispose();
        staging.Dispose();
        layer.Dispose();
    }

    private VkDescriptorSet AllocateAndUpdateDescriptorSet(
        FrameBuffers frame,
        ReadOnlySpan<Texture> sectionTextures,
        Span<VkDescriptorImageInfo> imageInfos)
    {
        var setLayout = pipeline.DescriptorSetLayout;
        var allocInfo = new VkDescriptorSetAllocateInfo
        {
            DescriptorPool = frame.DescriptorPool,
            DescriptorSetCount = 1,
            PSetLayouts = &setLayout,
        };
        VkDescriptorSet set = default;
        layer.Vk.AllocateDescriptorSets(layer.Device, &allocInfo, &set).EnsureSuccess("vkAllocateDescriptorSets");

        for (var j = 0; j < TextureSlots; j++)
        {
            var tex = j < sectionTextures.Length ? RequireTexture(sectionTextures[j].Backend) : fallbackTexture;
            imageInfos[j] = new()
            {
                Sampler = tex.Sampler,
                ImageView = tex.ImageView,
                ImageLayout = VkImageLayout.ShaderReadOnlyOptimal,
            };
        }

        fixed (VkDescriptorImageInfo* pImageInfos = imageInfos)
        {
            var write = new VkWriteDescriptorSet
            {
                DstSet = set,
                DstBinding = 0,
                DstArrayElement = 0,
                DescriptorCount = TextureSlots,
                DescriptorType = VkDescriptorType.CombinedImageSampler,
                PImageInfo = pImageInfos,
            };
            layer.Vk.UpdateDescriptorSets(layer.Device, 1, &write, 0, null);
        }

        return set;
    }

    private void EnsureVertexCapacity(FrameBuffers frame, int requiredVertices)
    {
        if (requiredVertices <= frame.VertexCapacity)
            return;

        var newCapacity = (int)BitOperations.RoundUpToPowerOf2((uint)Math.Max(requiredVertices, InitialVertexCapacity));
        var newBuffer = layer.CreateBuffer(
            (ulong)(newCapacity * SpriteBatchVertex.Size),
            VkBufferUsageFlags.VertexBuffer,
            VulkanMemoryUsage.CpuToGpu);

        if (frame.VertexCursor > 0)
        {
            var copyBytes = frame.VertexCursor * SpriteBatchVertex.Size;
            new ReadOnlySpan<byte>((void*)frame.VertexBuffer.MappedPointer, copyBytes)
                .CopyTo(new Span<byte>((void*)newBuffer.MappedPointer, copyBytes));
        }

        layer.Retire(frame.VertexBuffer);
        frame.VertexBuffer = newBuffer;
        frame.VertexCapacity = newCapacity;
    }

    private void EnsureIndexCapacity(int quadVertexCount)
    {
        if (quadVertexCount <= indices.VertexCapacity)
            return;

        var newCapacity = (int)BitOperations.RoundUpToPowerOf2((uint)Math.Max(quadVertexCount + 1, InitialVertexCapacity));
        var indexCount = newCapacity / 4 * 6;
        var newBuffer = layer.CreateBuffer(
            (ulong)(indexCount * sizeof(uint)),
            VkBufferUsageFlags.IndexBuffer,
            VulkanMemoryUsage.CpuToGpu);

        var dst = new Span<uint>((void*)newBuffer.MappedPointer, indexCount);
        uint vertexIndex = 0;

        for (var i = 0; i < indexCount; i += 6)
        {
            dst[i] = vertexIndex + 2u;
            dst[i + 1] = vertexIndex + 3u;
            dst[i + 2] = vertexIndex + 1u;
            dst[i + 3] = vertexIndex + 1u;
            dst[i + 4] = vertexIndex;
            dst[i + 5] = vertexIndex + 2u;
            vertexIndex += 4u;
        }

        if (!indices.Buffer.IsNull)
            layer.Retire(indices.Buffer);

        indices = new(newBuffer, newCapacity);
    }

    private static FrameBuffers CreateFrameBuffers(VkLayer layer, int initialVertexCapacity)
    {
        var poolSize = new VkDescriptorPoolSize
        {
            Type = VkDescriptorType.CombinedImageSampler,
            DescriptorCount = DescriptorSetsPerFrame * TextureSlots,
        };
        var poolInfo = new VkDescriptorPoolCreateInfo
        {
            MaxSets = DescriptorSetsPerFrame,
            PoolSizeCount = 1,
            PPoolSizes = &poolSize,
        };
        var pool = layer.CreateDescriptorPool(in poolInfo);
        var vertexBuffer = layer.CreateBuffer(
            (ulong)(initialVertexCapacity * SpriteBatchVertex.Size),
            VkBufferUsageFlags.VertexBuffer,
            VulkanMemoryUsage.CpuToGpu);
        return new(pool, vertexBuffer, initialVertexCapacity);
    }

    private static byte[] LoadEmbeddedSpirV(string resourceName)
    {
        using var stream = typeof(VulkanGraphics2DBackend).Assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"Missing embedded SPIR-V shader resource '{resourceName}'.");
        var bytes = new byte[stream.Length];
        stream.ReadExactly(bytes);
        return bytes;
    }

    private static PipelineResources CreatePipeline(VkLayer layer, VkFormat colorFormat)
    {
        var spirv = LoadEmbeddedSpirV(SpriteBatchShaderResource);
        var shaderModule = layer.CreateShaderModule(spirv);

        var binding = new VkDescriptorSetLayoutBinding
        {
            Binding = 0,
            DescriptorType = VkDescriptorType.CombinedImageSampler,
            DescriptorCount = TextureSlots,
            StageFlags = VkShaderStageFlags.Fragment,
        };
        var setLayoutInfo = new VkDescriptorSetLayoutCreateInfo
        {
            BindingCount = 1,
            PBindings = &binding,
        };
        var descriptorSetLayout = layer.CreateDescriptorSetLayout(in setLayoutInfo);

        var pipelineLayoutInfo = new VkPipelineLayoutCreateInfo
        {
            SetLayoutCount = 1,
            PSetLayouts = &descriptorSetLayout,
        };
        var pipelineLayout = layer.CreatePipelineLayout(in pipelineLayoutInfo);

        ReadOnlySpan<byte> vertexEntry = "vertexMain\0"u8;
        ReadOnlySpan<byte> fragmentEntry = "fragmentMain\0"u8;

        fixed (byte* pVertexEntry = vertexEntry)
        fixed (byte* pFragmentEntry = fragmentEntry)
        {
            var stages = stackalloc VkPipelineShaderStageCreateInfo[2];
            stages[0] = new() { Stage = VkShaderStageFlags.Vertex, Module = shaderModule, PName = pVertexEntry };
            stages[1] = new() { Stage = VkShaderStageFlags.Fragment, Module = shaderModule, PName = pFragmentEntry };

            var vertexBinding = new VkVertexInputBindingDescription
            {
                Binding = 0,
                Stride = (uint)SpriteBatchVertex.Size,
                InputRate = VkVertexInputRate.Vertex,
            };
            var attrs = stackalloc VkVertexInputAttributeDescription[4];
            attrs[0] = new() { Location = 0, Binding = 0, Format = VkFormat.R32g32Sfloat, Offset = 0 };
            attrs[1] = new() { Location = 1, Binding = 0, Format = VkFormat.R32g32b32a32Sfloat, Offset = 8 };
            attrs[2] = new() { Location = 2, Binding = 0, Format = VkFormat.R32g32Sfloat, Offset = 24 };
            attrs[3] = new() { Location = 3, Binding = 0, Format = VkFormat.R32Sfloat, Offset = 32 };

            var vertexInput = new VkPipelineVertexInputStateCreateInfo
            {
                VertexBindingDescriptionCount = 1,
                PVertexBindingDescriptions = &vertexBinding,
                VertexAttributeDescriptionCount = 4,
                PVertexAttributeDescriptions = attrs,
            };
            var inputAssembly = new VkPipelineInputAssemblyStateCreateInfo
            {
                Topology = VkPrimitiveTopology.TriangleList,
            };
            var viewportState = new VkPipelineViewportStateCreateInfo
            {
                ViewportCount = 1,
                ScissorCount = 1,
            };
            var rasterizer = new VkPipelineRasterizationStateCreateInfo
            {
                PolygonMode = VkPolygonMode.Fill,
                CullMode = VkCullModeFlags.Back,
                FrontFace = VkFrontFace.CounterClockwise,
                LineWidth = 1f,
            };
            var multisample = new VkPipelineMultisampleStateCreateInfo
            {
                RasterizationSamples = VkSampleCountFlags.Vk1,
            };
            var colorBlendAttachment = new VkPipelineColorBlendAttachmentState
            {
                BlendEnable = VkBool32.True,
                SrcColorBlendFactor = VkBlendFactor.SrcAlpha,
                DstColorBlendFactor = VkBlendFactor.OneMinusSrcAlpha,
                ColorBlendOp = VkBlendOp.Add,
                SrcAlphaBlendFactor = VkBlendFactor.One,
                DstAlphaBlendFactor = VkBlendFactor.OneMinusSrcAlpha,
                AlphaBlendOp = VkBlendOp.Add,
                ColorWriteMask = VkColorComponentFlags.R | VkColorComponentFlags.G | VkColorComponentFlags.B | VkColorComponentFlags.A,
            };
            var colorBlend = new VkPipelineColorBlendStateCreateInfo
            {
                AttachmentCount = 1,
                PAttachments = &colorBlendAttachment,
            };
            var dynamicStates = stackalloc VkDynamicState[2];
            dynamicStates[0] = VkDynamicState.Viewport;
            dynamicStates[1] = VkDynamicState.Scissor;
            var dynamicState = new VkPipelineDynamicStateCreateInfo
            {
                DynamicStateCount = 2,
                PDynamicStates = dynamicStates,
            };

            var format = colorFormat;
            var renderingCreateInfo = new VkPipelineRenderingCreateInfo
            {
                ColorAttachmentCount = 1,
                PColorAttachmentFormats = &format,
            };

            var pipelineInfo = new VkGraphicsPipelineCreateInfo
            {
                PNext = &renderingCreateInfo,
                StageCount = 2,
                PStages = stages,
                PVertexInputState = &vertexInput,
                PInputAssemblyState = &inputAssembly,
                PViewportState = &viewportState,
                PRasterizationState = &rasterizer,
                PMultisampleState = &multisample,
                PColorBlendState = &colorBlend,
                PDynamicState = &dynamicState,
                Layout = pipelineLayout,
            };

            var graphicsPipeline = layer.CreateGraphicsPipeline(in pipelineInfo);
            layer.Retire(shaderModule);
            return new(descriptorSetLayout, pipelineLayout, graphicsPipeline);
        }
    }

    private static VulkanTextureBackend RequireTexture(ITextureBackend texture) =>
        texture as VulkanTextureBackend
        ?? throw new InvalidOperationException("Texture backend does not belong to Vulkan.");

    private readonly record struct PipelineResources(
        VkDescriptorSetLayout DescriptorSetLayout,
        VkPipelineLayout Layout,
        VkPipeline Pipeline);

    private readonly record struct QuadIndices(VulkanBuffer Buffer, int VertexCapacity);

    private class FrameBuffers(VkDescriptorPool descriptorPool, VulkanBuffer vertexBuffer, int vertexCapacity)
    {
        internal VkDescriptorPool DescriptorPool => descriptorPool;
        internal VulkanBuffer VertexBuffer = vertexBuffer;
        internal int VertexCapacity = vertexCapacity;
        internal int VertexCursor;
    }
}
