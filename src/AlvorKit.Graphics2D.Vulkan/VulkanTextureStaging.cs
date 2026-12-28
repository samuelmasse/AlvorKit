namespace AlvorKit;

/// <summary>Reuses a single host-visible Vulkan staging buffer across synchronous GPU uploads.</summary>
internal unsafe class VulkanTextureStaging(Vk vk, VkDevice device, VulkanMemoryAllocator allocator) : IDisposable
{
    internal const ulong BatchMinCapacity = 16 * 1024 * 1024;
    private const ulong MinCapacity = 256 * 1024;
    private const ulong OffsetAlignment = 512;

    private VulkanBuffer buffer;

    /// <summary>Gets the currently allocated staging buffer handle.</summary>
    internal VkBuffer Buffer => buffer.Buffer;

    /// <summary>Gets the currently allocated byte capacity of the staging buffer.</summary>
    internal ulong Capacity => buffer.Size;

    /// <summary>Copies <paramref name="data"/> into offset 0 of the staging buffer and returns its handle.</summary>
    internal VkBuffer Copy(ReadOnlySpan<byte> data)
    {
        EnsureCapacity((ulong)data.Length, MinCapacity);
        CopyIntoOffset(data, 0ul);
        return buffer.Buffer;
    }

    /// <summary>Ensures the staging buffer holds at least <see cref="BatchMinCapacity"/> or <paramref name="requiredBytes"/>.</summary>
    internal void EnsureBatchCapacity(ulong requiredBytes) =>
        EnsureCapacity(requiredBytes, BatchMinCapacity);

    /// <summary>Attempts to bump-allocate and copy <paramref name="data"/> at an aligned offset from <paramref name="cursor"/>.</summary>
    internal bool TryCopyAt(ReadOnlySpan<byte> data, ref ulong cursor, out ulong offset)
    {
        var aligned = AlignUp(cursor, OffsetAlignment);
        var length = (ulong)data.Length;

        if (buffer.Buffer.IsNull || aligned > buffer.Size || length > buffer.Size - aligned)
        {
            offset = 0ul;
            return false;
        }

        CopyIntoOffset(data, aligned);
        offset = aligned;
        cursor = aligned + length;
        return true;
    }

    /// <summary>Destroys the cached staging buffer and frees its host-visible memory allocation.</summary>
    public void Dispose() => DestroyBufferNow();

    private void CopyIntoOffset(ReadOnlySpan<byte> data, ulong offset)
    {
        if (data.IsEmpty)
            return;

        data.CopyTo(new Span<byte>((byte*)buffer.Allocation.MappedPointer + offset, data.Length));
    }

    private void EnsureCapacity(ulong requiredBytes, ulong floorCapacity)
    {
        var targetBytes = Math.Max(requiredBytes, floorCapacity);

        if (!buffer.Buffer.IsNull && buffer.Size >= targetBytes)
            return;

        DestroyBufferNow();

        var capacity = ComputeCapacity(targetBytes, floorCapacity);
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

    private static ulong ComputeCapacity(ulong requiredBytes, ulong floorCapacity)
    {
        var capacity = floorCapacity;

        while (capacity < requiredBytes)
            capacity <<= 1;

        return capacity;
    }

    private static ulong AlignUp(ulong value, ulong alignment) =>
        (value + alignment - 1ul) & ~(alignment - 1ul);
}
