namespace AlvorKit;

/// <summary>Reuses a single host-visible Vulkan staging buffer across synchronous GPU uploads.</summary>
internal unsafe class VulkanTextureStaging(Vk vk, VkDevice device, VulkanMemoryAllocator allocator) : IDisposable
{
    private const ulong MinCapacity = 256 * 1024;

    private VulkanBuffer buffer;

    /// <summary>Copies <paramref name="data"/> into the staging buffer and returns its handle.</summary>
    internal VkBuffer Copy(ReadOnlySpan<byte> data)
    {
        EnsureCapacity((ulong)data.Length);
        data.CopyTo(new Span<byte>((void*)buffer.Allocation.MappedPointer, data.Length));
        return buffer.Buffer;
    }

    /// <summary>Destroys the cached staging buffer and frees its host-visible memory allocation.</summary>
    public void Dispose() => DestroyBufferNow();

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
        vk.CreateBuffer(device, &info, null, &handle).EnsureSuccess("vkCreateBuffer");

        VkMemoryRequirements req = default;
        vk.GetBufferMemoryRequirements(device, handle, &req);
        var allocation = allocator.Allocate(req, VulkanMemoryUsage.CpuToGpu, isOptimalImage: false);
        vk.BindBufferMemory(device, handle, allocation.Memory, allocation.Offset).EnsureSuccess("vkBindBufferMemory");
        buffer = new(handle, allocation, capacity);
    }

    private void DestroyBufferNow()
    {
        if (buffer.Buffer.IsNull)
            return;

        vk.DestroyBuffer(device, buffer.Buffer, null);
        allocator.Free(buffer.Allocation);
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
