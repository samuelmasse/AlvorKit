namespace AlvorKit;

/// <summary>Sub-allocates Vulkan buffers and images from pooled <see cref="VkDeviceMemory"/> slabs with separate linear and optimal pools.</summary>
public unsafe class VulkanMemoryAllocator : IDisposable
{
    /// <summary>Default slab block size (32 MiB) used for sub-allocated Vulkan memory pools.</summary>
    public const ulong DefaultSlabSize = 32UL * 1024UL * 1024UL;

    private readonly Vk vk;
    private readonly VkDevice device;
    private readonly VkPhysicalDeviceMemoryProperties memoryProperties;
    private readonly ulong slabSize;
    private readonly List<SlabBlock> blocks = [];
    private readonly Lock sync = new();
    private int nextBlockId = 1;
    private bool disposed;

    /// <summary>Gets the number of currently live native <see cref="VkDeviceMemory"/> blocks.</summary>
    public int LiveBlockCount
    {
        get
        {
            lock (sync)
                return blocks.Count;
        }
    }

    /// <summary>Creates an allocator querying memory properties from <paramref name="physicalDevice"/>.</summary>
    public VulkanMemoryAllocator(Vk vk, VkPhysicalDevice physicalDevice, VkDevice device)
        : this(vk, device, QueryMemoryProperties(vk, physicalDevice), DefaultSlabSize) { }

    /// <summary>Creates an allocator with explicit memory properties and slab size.</summary>
    public VulkanMemoryAllocator(Vk vk, VkDevice device, VkPhysicalDeviceMemoryProperties memoryProperties, ulong slabSize)
    {
        if (slabSize == 0)
            throw new ArgumentOutOfRangeException(nameof(slabSize), "Slab size must be positive.");

        this.vk = vk;
        this.device = device;
        this.memoryProperties = memoryProperties;
        this.slabSize = slabSize;
    }

    /// <summary>Allocates device memory satisfying <paramref name="requirements"/> for a buffer or image.</summary>
    public VulkanAllocation Allocate(VkMemoryRequirements requirements, VulkanMemoryUsage usage, bool isOptimalImage)
    {
        lock (sync)
        {
            ObjectDisposedException.ThrowIf(disposed, this);

            var size = Math.Max(1UL, requirements.Size);
            var alignment = Math.Max(1UL, requirements.Alignment);
            var memoryTypeIndex = FindMemoryTypeIndex(requirements.MemoryTypeBits, usage);
            var hostVisible = usage != VulkanMemoryUsage.GpuOnly;

            if (size > slabSize / 2)
                return AllocateDedicated(size, memoryTypeIndex, hostVisible);

            foreach (var block in blocks)
            {
                if (block.IsDedicated || block.MemoryTypeIndex != memoryTypeIndex || block.IsOptimalImage != isOptimalImage)
                    continue;

                if (block.TryAllocate(size, alignment, out var offset))
                {
                    var mapped = block.MappedBase != 0 ? block.MappedBase + (nint)offset : 0;
                    return new(block.Memory, offset, size, mapped, block.Id, IsDedicated: false);
                }
            }

            var created = CreateBlock(slabSize, memoryTypeIndex, isOptimalImage, hostVisible, isDedicated: false);
            blocks.Add(created);

            if (!created.TryAllocate(size, alignment, out var firstOffset))
                throw new InvalidOperationException("Fresh Vulkan memory slab failed to satisfy sub-allocation.");

            var firstMapped = created.MappedBase != 0 ? created.MappedBase + (nint)firstOffset : 0;
            return new(created.Memory, firstOffset, size, firstMapped, created.Id, IsDedicated: false);
        }
    }

    /// <summary>Returns a previously allocated slice to its slab or frees its dedicated block immediately.</summary>
    public void Free(VulkanAllocation allocation)
    {
        if (allocation.IsNull)
            return;

        lock (sync)
        {
            var index = FindBlockIndex(allocation.BlockId);

            if (index < 0)
                return;

            var block = blocks[index];

            if (block.IsDedicated)
            {
                FreeBlockNative(block);
                blocks.RemoveAt(index);
                return;
            }

            block.Free(allocation.Offset, allocation.Size);
        }
    }

    /// <summary>Unmaps and frees all remaining native <see cref="VkDeviceMemory"/> blocks.</summary>
    public void Dispose()
    {
        lock (sync)
        {
            if (disposed)
                return;

            disposed = true;

            foreach (var block in blocks)
                FreeBlockNative(block);

            blocks.Clear();
        }
    }

    private VulkanAllocation AllocateDedicated(ulong size, uint memoryTypeIndex, bool hostVisible)
    {
        var block = CreateBlock(size, memoryTypeIndex, isOptimalImage: false, hostVisible, isDedicated: true);
        blocks.Add(block);
        return new(block.Memory, 0UL, size, block.MappedBase, block.Id, IsDedicated: true);
    }

    private SlabBlock CreateBlock(ulong size, uint memoryTypeIndex, bool isOptimalImage, bool hostVisible, bool isDedicated)
    {
        var allocInfo = new VkMemoryAllocateInfo
        {
            AllocationSize = size,
            MemoryTypeIndex = memoryTypeIndex,
        };

        VkDeviceMemory memory = default;
        vk.AllocateMemory(device, &allocInfo, null, &memory).EnsureSuccess("vkAllocateMemory");

        nint mappedBase = 0;

        if (hostVisible)
        {
            void* mapped = null;
            vk.MapMemory(device, memory, 0, size, VkMemoryMapFlags.None, &mapped).EnsureSuccess("vkMapMemory");
            mappedBase = (nint)mapped;
        }

        return new(nextBlockId++, memory, size, memoryTypeIndex, isOptimalImage, isDedicated, mappedBase);
    }

    private void FreeBlockNative(SlabBlock block)
    {
        if (block.MappedBase != 0)
            vk.UnmapMemory(device, block.Memory);

        vk.FreeMemory(device, block.Memory, null);
    }

    private int FindBlockIndex(int blockId)
    {
        for (var i = 0; i < blocks.Count; i++)
        {
            if (blocks[i].Id == blockId)
                return i;
        }

        return -1;
    }

    private uint FindMemoryTypeIndex(uint memoryTypeBits, VulkanMemoryUsage usage)
    {
        var (preferred, required) = usage switch
        {
            VulkanMemoryUsage.GpuOnly => (
                VkMemoryPropertyFlags.DeviceLocal,
                VkMemoryPropertyFlags.DeviceLocal),
            VulkanMemoryUsage.CpuToGpu => (
                VkMemoryPropertyFlags.HostVisible | VkMemoryPropertyFlags.HostCoherent,
                VkMemoryPropertyFlags.HostVisible | VkMemoryPropertyFlags.HostCoherent),
            VulkanMemoryUsage.GpuToCpu => (
                VkMemoryPropertyFlags.HostVisible | VkMemoryPropertyFlags.HostCoherent | VkMemoryPropertyFlags.HostCached,
                VkMemoryPropertyFlags.HostVisible | VkMemoryPropertyFlags.HostCoherent),
            _ => throw new ArgumentOutOfRangeException(nameof(usage), usage, null),
        };

        if (TryFindMemoryType(memoryTypeBits, preferred, out var preferredIndex))
            return preferredIndex;

        if (TryFindMemoryType(memoryTypeBits, required, out var requiredIndex))
            return requiredIndex;

        if (TryFindMemoryType(memoryTypeBits, VkMemoryPropertyFlags.None, out var fallbackIndex))
            return fallbackIndex;

        throw new InvalidOperationException(
            $"No compatible Vulkan memory type found for usage {usage} and bits 0x{memoryTypeBits:X}.");
    }

    private bool TryFindMemoryType(uint memoryTypeBits, VkMemoryPropertyFlags flags, out uint index)
    {
        var count = memoryProperties.MemoryTypeCount;

        for (uint i = 0; i < count; i++)
        {
            if ((memoryTypeBits & (1u << (int)i)) == 0)
                continue;

            var props = memoryProperties.MemoryTypes[(int)i].PropertyFlags;

            if ((props & flags) == flags)
            {
                index = i;
                return true;
            }
        }

        index = 0;
        return false;
    }

    private static VkPhysicalDeviceMemoryProperties QueryMemoryProperties(Vk vk, VkPhysicalDevice physicalDevice)
    {
        VkPhysicalDeviceMemoryProperties props = default;
        vk.GetPhysicalDeviceMemoryProperties(physicalDevice, &props);
        return props;
    }

    private static ulong AlignUp(ulong value, ulong alignment)
    {
        var remainder = value % alignment;
        return remainder == 0 ? value : value + (alignment - remainder);
    }

    private class SlabBlock
    {
        private readonly List<FreeSpan> freeSpans;
        private readonly SlabMeta meta;

        internal int Id => meta.Id;
        internal VkDeviceMemory Memory => meta.Memory;
        internal uint MemoryTypeIndex => meta.MemoryTypeIndex;
        internal bool IsOptimalImage => meta.IsOptimalImage;
        internal bool IsDedicated => meta.IsDedicated;
        internal nint MappedBase => meta.MappedBase;

        internal SlabBlock(
            int id,
            VkDeviceMemory memory,
            ulong size,
            uint memoryTypeIndex,
            bool isOptimalImage,
            bool isDedicated,
            nint mappedBase)
        {
            meta = new(id, memory, memoryTypeIndex, isOptimalImage, isDedicated, mappedBase);
            freeSpans = isDedicated ? [] : [new(0UL, size)];
        }

        internal bool TryAllocate(ulong size, ulong alignment, out ulong offset)
        {
            for (var i = 0; i < freeSpans.Count; i++)
            {
                var span = freeSpans[i];
                var aligned = AlignUp(span.Offset, alignment);
                var padding = aligned - span.Offset;

                if (padding > span.Size || span.Size - padding < size)
                    continue;

                var end = aligned + size;
                var spanEnd = span.Offset + span.Size;
                freeSpans.RemoveAt(i);

                if (end < spanEnd)
                    freeSpans.Insert(i, new(end, spanEnd - end));

                if (padding > 0)
                    freeSpans.Insert(i, new(span.Offset, padding));

                offset = aligned;
                return true;
            }

            offset = 0;
            return false;
        }

        internal void Free(ulong offset, ulong size)
        {
            var insertAt = 0;

            while (insertAt < freeSpans.Count && freeSpans[insertAt].Offset < offset)
                insertAt++;

            freeSpans.Insert(insertAt, new(offset, size));

            if (insertAt + 1 < freeSpans.Count)
            {
                var curr = freeSpans[insertAt];
                var next = freeSpans[insertAt + 1];

                if (curr.Offset + curr.Size == next.Offset)
                {
                    freeSpans[insertAt] = new(curr.Offset, curr.Size + next.Size);
                    freeSpans.RemoveAt(insertAt + 1);
                }
            }

            if (insertAt > 0)
            {
                var prev = freeSpans[insertAt - 1];
                var curr = freeSpans[insertAt];

                if (prev.Offset + prev.Size == curr.Offset)
                {
                    freeSpans[insertAt - 1] = new(prev.Offset, prev.Size + curr.Size);
                    freeSpans.RemoveAt(insertAt);
                }
            }
        }

        private readonly record struct SlabMeta(
            int Id,
            VkDeviceMemory Memory,
            uint MemoryTypeIndex,
            bool IsOptimalImage,
            bool IsDedicated,
            nint MappedBase);

        private readonly record struct FreeSpan(ulong Offset, ulong Size);
    }
}
