namespace AlvorKit;

/// <summary>Vulkan 1.3 dynamic-rendering implementation of <see cref="IGraphics2DBackend"/> using build-time compiled SPIR-V.</summary>
public unsafe class VulkanGraphics2DBackend : IGraphics2DBackend
{
    private const int TextureSlots = 16;
    private const int InitialVertexCapacity = 4096;
    private const uint DescriptorSetsPerFrame = 512;

    private readonly VkLayer layer;
    private readonly VulkanImmediateSubmitter submitter;
    private readonly IVulkanRenderTargetProvider renderTarget;
    private readonly VulkanTextureBackend fallbackTexture;
    private readonly VulkanSpriteBatchPipeline pipeline;
    private readonly VulkanSpriteBatchFrame[] frames;
    private QuadIndices indices;
    private int currentFrame;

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
        this.renderTarget = renderTarget;

        fallbackTexture = new(layer, submitter, (1u, 1u));
        ReadOnlySpan<byte> white = [255, 255, 255, 255];
        fallbackTexture.Upload(white, generateMipmaps: false);

        pipeline = VulkanSpriteBatchPipeline.Create(layer, renderTarget.ColorFormat, TextureSlots);
        frames = new VulkanSpriteBatchFrame[framesInFlight];

        for (var i = 0; i < framesInFlight; i++)
            frames[i] = VulkanSpriteBatchFrame.Create(layer, InitialVertexCapacity, DescriptorSetsPerFrame, TextureSlots);

        EnsureIndexCapacity(InitialVertexCapacity);
    }

    /// <summary>Resets per-frame vertex cursors and descriptor pools once <paramref name="frameIndex"/>'s fence completes.</summary>
    public void BeginFrame(int frameIndex)
    {
        currentFrame = ((frameIndex % frames.Length) + frames.Length) % frames.Length;
        var frame = frames[currentFrame];
        frame.VertexCursor = 0;
        layer.Vk.ResetDescriptorPool(layer.Device, frame.DescriptorPool, VkDescriptorPoolResetFlags.None)
            .EnsureSuccess("vkResetDescriptorPool");
    }

    /// <inheritdoc />
    public ITextureBackend CreateTexture(Vec2u size) => new VulkanTextureBackend(layer, submitter, size);

    /// <inheritdoc />
    public void CopyTextureRegions(ITextureBackend source, ITextureBackend destination, ReadOnlySpan<TextureCopyRegion> regions)
    {
        if (regions.Length == 0)
            return;

        VulkanTextureCopy.CopyRegions(layer, submitter, RequireTexture(source), RequireTexture(destination), regions);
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
        frame.EnsureVertexCapacity(layer, neededVertices, InitialVertexCapacity);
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
        var vkViewport = new VkViewport { X = vpX, Y = vpY + vpH, Width = vpW, Height = -vpH, MinDepth = 0f, MaxDepth = 1f };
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
        fallbackTexture.Dispose();
        layer.Dispose();
    }

    private VkDescriptorSet AllocateAndUpdateDescriptorSet(
        VulkanSpriteBatchFrame frame,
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
            IVulkanSampledTexture tex = j < sectionTextures.Length
                ? RequireSampledTexture(sectionTextures[j].Backend)
                : fallbackTexture;
            imageInfos[j] = new() { Sampler = tex.Sampler, ImageView = tex.ImageView, ImageLayout = VkImageLayout.ShaderReadOnlyOptimal };
        }

        fixed (VkDescriptorImageInfo* pImageInfos = imageInfos)
        {
            var write = new VkWriteDescriptorSet
            {
                DstSet = set, DstBinding = 0, DstArrayElement = 0, DescriptorCount = TextureSlots,
                DescriptorType = VkDescriptorType.CombinedImageSampler, PImageInfo = pImageInfos,
            };
            layer.Vk.UpdateDescriptorSets(layer.Device, 1, &write, 0, null);
        }

        return set;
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

    private static VulkanTextureBackend RequireTexture(ITextureBackend texture) =>
        texture as VulkanTextureBackend
        ?? throw new InvalidOperationException("Texture backend does not belong to Vulkan.");

    private static IVulkanSampledTexture RequireSampledTexture(ITextureBackend texture) =>
        texture as IVulkanSampledTexture
        ?? throw new InvalidOperationException("Texture backend does not expose a Vulkan sampled texture.");

    private readonly record struct QuadIndices(VulkanBuffer Buffer, int VertexCapacity);
}
