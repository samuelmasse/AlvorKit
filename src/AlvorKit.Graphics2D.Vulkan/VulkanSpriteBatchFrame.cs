namespace AlvorKit;

/// <summary>Manages per-frame vertex buffers, descriptor pools, and the shared quad index buffer for 2D sprite batching.</summary>
internal unsafe class VulkanSpriteBatchFrame(VkDescriptorPool descriptorPool, VulkanBuffer vertexBuffer, int vertexCapacity)
{
    private readonly VkDescriptorPool descriptorPool = descriptorPool;
    private VulkanBuffer vertexBuffer = vertexBuffer;
    private int vertexCapacity = vertexCapacity;
    private int vertexCursor;

    /// <summary>Gets the per-frame descriptor pool reset at frame start.</summary>
    internal VkDescriptorPool DescriptorPool => descriptorPool;

    /// <summary>Gets or sets the mapped host-visible vertex buffer.</summary>
    internal ref VulkanBuffer VertexBuffer => ref vertexBuffer;

    /// <summary>Gets or sets the vertex capacity of <see cref="VertexBuffer"/>.</summary>
    internal ref int VertexCapacity => ref vertexCapacity;

    /// <summary>Gets or sets the next free vertex offset within this frame.</summary>
    internal ref int VertexCursor => ref vertexCursor;

    /// <summary>Creates a per-frame descriptor pool and initial vertex buffer.</summary>
    internal static VulkanSpriteBatchFrame Create(VkLayer layer, int initialVertexCapacity, uint descriptorSetsPerFrame, int textureSlots)
    {
        var poolSize = new VkDescriptorPoolSize
        {
            Type = VkDescriptorType.CombinedImageSampler,
            DescriptorCount = descriptorSetsPerFrame * (uint)textureSlots,
        };
        var poolInfo = new VkDescriptorPoolCreateInfo
        {
            MaxSets = descriptorSetsPerFrame,
            PoolSizeCount = 1,
            PPoolSizes = &poolSize,
        };
        var pool = layer.CreateDescriptorPool(in poolInfo);
        var buffer = layer.CreateBuffer(
            (ulong)(initialVertexCapacity * SpriteBatchVertex.Size),
            VkBufferUsageFlags.VertexBuffer,
            VulkanMemoryUsage.CpuToGpu);
        return new(pool, buffer, initialVertexCapacity);
    }

    /// <summary>Grows the host-visible vertex buffer if <paramref name="requiredVertices"/> exceeds capacity.</summary>
    internal void EnsureVertexCapacity(VkLayer layer, int requiredVertices, int initialVertexCapacity)
    {
        if (requiredVertices <= vertexCapacity)
            return;

        var newCapacity = (int)BitOperations.RoundUpToPowerOf2((uint)Math.Max(requiredVertices, initialVertexCapacity));
        var newBuffer = layer.CreateBuffer(
            (ulong)(newCapacity * SpriteBatchVertex.Size),
            VkBufferUsageFlags.VertexBuffer,
            VulkanMemoryUsage.CpuToGpu);

        if (vertexCursor > 0)
        {
            var copyBytes = vertexCursor * SpriteBatchVertex.Size;
            new ReadOnlySpan<byte>((void*)vertexBuffer.MappedPointer, copyBytes)
                .CopyTo(new Span<byte>((void*)newBuffer.MappedPointer, copyBytes));
        }

        layer.Retire(vertexBuffer);
        vertexBuffer = newBuffer;
        vertexCapacity = newCapacity;
    }
}
