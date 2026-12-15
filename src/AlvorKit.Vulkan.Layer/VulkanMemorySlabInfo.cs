namespace AlvorKit;

/// <summary>Immutable descriptor for a native <see cref="VkDeviceMemory"/> slab or dedicated block.</summary>
/// <param name="Id">Unique allocator-assigned block identifier.</param>
/// <param name="Memory">Native Vulkan device memory handle.</param>
/// <param name="Size">Total reserved size of the native block in bytes.</param>
/// <param name="MemoryTypeIndex">Physical device memory type index backing the block.</param>
/// <param name="IsOptimalImage">Whether the slab is reserved exclusively for optimal-tiling images.</param>
/// <param name="IsDedicated">Whether the block serves a single oversized allocation.</param>
/// <param name="MappedBase">Persistently mapped CPU base pointer for host-visible blocks, or zero.</param>
internal readonly record struct VulkanMemorySlabInfo(
    int Id,
    VkDeviceMemory Memory,
    ulong Size,
    uint MemoryTypeIndex,
    bool IsOptimalImage,
    bool IsDedicated,
    nint MappedBase);
