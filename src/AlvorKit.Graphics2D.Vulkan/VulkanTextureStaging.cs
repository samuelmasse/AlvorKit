namespace AlvorKit;

/// <summary>Reuses a single host-visible Vulkan staging buffer across synchronous texture uploads.</summary>
internal unsafe class VulkanTextureStaging(VkLayer layer) : IDisposable
{
    private const ulong MinCapacity = 256 * 1024;

    private readonly Lock sync = new();
    private VulkanBuffer buffer;
    private bool disposed;

    /// <summary>Copies <paramref name="data"/> into the staging buffer and executes <paramref name="record"/> synchronously.</summary>
    internal void CopyAndSubmit(
        ReadOnlySpan<byte> data,
        VulkanImmediateSubmitter submitter,
        Action<VkCommandBuffer, VkBuffer> record)
    {
        lock (sync)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            EnsureCapacity((ulong)data.Length);
            data.CopyTo(new Span<byte>((void*)buffer.Allocation.MappedPointer, data.Length));
            var stagingBuffer = buffer.Buffer;
            submitter.Submit(cmd => record(cmd, stagingBuffer));
        }
    }

    /// <summary>Destroys the cached staging buffer and frees its host-visible memory allocation.</summary>
    public void Dispose()
    {
        lock (sync)
        {
            if (disposed)
                return;

            disposed = true;
            DestroyBufferNow();
        }
    }

    private void EnsureCapacity(ulong requiredBytes)
    {
        if (!buffer.Buffer.IsNull && buffer.Size >= requiredBytes)
            return;

        DestroyBufferNow();

        var capacity = ComputeCapacity(requiredBytes);
        var info = new VkBufferCreateInfo
        {
            Size = capacity,
            Usage = VkBufferUsageFlags.TransferSrc,
            SharingMode = VkSharingMode.Exclusive,
        };
        VkBuffer handle = default;
        layer.Vk.CreateBuffer(layer.Device, &info, null, &handle).EnsureSuccess("vkCreateBuffer");

        VkMemoryRequirements req = default;
        layer.Vk.GetBufferMemoryRequirements(layer.Device, handle, &req);
        var allocation = layer.Allocator.Allocate(req, VulkanMemoryUsage.CpuToGpu, isOptimalImage: false);
        layer.Vk.BindBufferMemory(layer.Device, handle, allocation.Memory, allocation.Offset).EnsureSuccess("vkBindBufferMemory");
        buffer = new(handle, allocation, capacity);
    }

    private void DestroyBufferNow()
    {
        if (buffer.Buffer.IsNull)
            return;

        layer.Vk.DestroyBuffer(layer.Device, buffer.Buffer, null);
        layer.Allocator.Free(buffer.Allocation);
        buffer = default;
    }

    private static ulong ComputeCapacity(ulong requiredBytes)
    {
        var capacity = MinCapacity;

        while (capacity < requiredBytes)
            capacity <<= 1;

        return capacity;
    }
}
