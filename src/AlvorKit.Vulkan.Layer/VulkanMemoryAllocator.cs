namespace AlvorKit;

/// <summary>
/// Sub-allocates Vulkan buffers and images from pooled <see cref="VkDeviceMemory"/> slabs with separate linear and optimal pools.
/// </summary>
/// <param name="vk">Native Vulkan dispatch interface.</param>
/// <param name="device">Logical Vulkan device handle.</param>
/// <param name="memoryProperties">Physical device memory properties used to select memory type indices.</param>
/// <param name="slabSize">Size in bytes of each pooled sub-allocation slab.</param>
public unsafe class VulkanMemoryAllocator(
    Vk vk,
    VkDevice device,
    VkPhysicalDeviceMemoryProperties memoryProperties,
    ulong slabSize) : IDisposable
{
    /// <summary>Default slab block size (32 MiB) used for sub-allocated Vulkan memory pools.</summary>
    public const ulong DefaultSlabSize = 32UL * 1024UL * 1024UL;

    private readonly ulong slabSize = ValidateSlabSize(slabSize);
    private readonly List<VulkanMemorySlab> blocks = [];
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
        : this(vk, device, VulkanMemoryTypes.QueryProperties(vk, physicalDevice), DefaultSlabSize) { }

    /// <summary>Captures an allocation-free snapshot of reserved and live sub-allocated Vulkan GPU memory.</summary>
    public VulkanMemoryStats GetStats()
    {
        lock (sync)
        {
            ulong devAlloc = 0;
            ulong devUsed = 0;
            ulong hostAlloc = 0;
            ulong hostUsed = 0;
            var slabs = 0;
            var dedicated = 0;

            for (var i = 0; i < blocks.Count; i++)
            {
                var block = blocks[i];
                var info = block.Info;

                if (info.IsDedicated)
                    dedicated++;
                else slabs++;

                if (info.MappedBase != 0)
                {
                    hostAlloc += info.Size;
                    hostUsed += block.UsedBytes;
                }
                else
                {
                    devAlloc += info.Size;
                    devUsed += block.UsedBytes;
                }
            }

            return new(devAlloc, devUsed, hostAlloc, hostUsed, slabs, dedicated);
        }
    }

    /// <summary>Allocates device memory satisfying <paramref name="requirements"/> for a buffer or image.</summary>
    public VulkanAllocation Allocate(VkMemoryRequirements requirements, VulkanMemoryUsage usage, bool isOptimalImage)
    {
        lock (sync)
        {
            ObjectDisposedException.ThrowIf(disposed, this);

            var size = Math.Max(1UL, requirements.Size);
            var alignment = Math.Max(1UL, requirements.Alignment);
            var memoryTypeIndex = VulkanMemoryTypes.FindIndex(memoryProperties, requirements.MemoryTypeBits, usage);
            var hostVisible = usage != VulkanMemoryUsage.GpuOnly;

            if (size > slabSize / 2)
                return AllocateDedicated(size, memoryTypeIndex, hostVisible);

            foreach (var block in blocks)
            {
                var info = block.Info;

                if (info.IsDedicated || info.MemoryTypeIndex != memoryTypeIndex || info.IsOptimalImage != isOptimalImage)
                    continue;

                if (block.TryAllocate(size, alignment, out var offset))
                {
                    var mapped = info.MappedBase != 0 ? info.MappedBase + (nint)offset : 0;
                    return new(info.Memory, offset, size, mapped, info.Id, IsDedicated: false);
                }
            }

            var created = CreateBlock(slabSize, memoryTypeIndex, isOptimalImage, hostVisible, isDedicated: false);
            blocks.Add(created);

            if (!created.TryAllocate(size, alignment, out var firstOffset))
                throw new InvalidOperationException("Fresh Vulkan memory slab failed to satisfy sub-allocation.");

            var createdInfo = created.Info;
            var firstMapped = createdInfo.MappedBase != 0 ? createdInfo.MappedBase + (nint)firstOffset : 0;
            return new(createdInfo.Memory, firstOffset, size, firstMapped, createdInfo.Id, IsDedicated: false);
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

            if (block.Info.IsDedicated)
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
        var info = block.Info;
        return new(info.Memory, 0UL, size, info.MappedBase, info.Id, IsDedicated: true);
    }

    private VulkanMemorySlab CreateBlock(
        ulong size, uint memoryTypeIndex, bool isOptimalImage, bool hostVisible, bool isDedicated)
    {
        var allocInfo = new VkMemoryAllocateInfo { AllocationSize = size, MemoryTypeIndex = memoryTypeIndex };
        VkDeviceMemory memory = default;
        vk.AllocateMemory(device, &allocInfo, null, &memory).EnsureSuccess("vkAllocateMemory");
        nint mappedBase = 0;

        if (hostVisible)
        {
            void* mapped = null;
            vk.MapMemory(device, memory, 0, size, VkMemoryMapFlags.None, &mapped).EnsureSuccess("vkMapMemory");
            mappedBase = (nint)mapped;
        }

        return new(new(nextBlockId++, memory, size, memoryTypeIndex, isOptimalImage, isDedicated, mappedBase));
    }

    private void FreeBlockNative(VulkanMemorySlab block)
    {
        var info = block.Info;

        if (info.MappedBase != 0)
            vk.UnmapMemory(device, info.Memory);

        vk.FreeMemory(device, info.Memory, null);
    }

    private int FindBlockIndex(int blockId)
    {
        for (var i = 0; i < blocks.Count; i++)
        {
            if (blocks[i].Info.Id == blockId)
                return i;
        }

        return -1;
    }

    private static ulong ValidateSlabSize(ulong slabSize)
    {
        if (slabSize == 0)
            throw new ArgumentOutOfRangeException(nameof(slabSize), "Slab size must be positive.");

        return slabSize;
    }
}
