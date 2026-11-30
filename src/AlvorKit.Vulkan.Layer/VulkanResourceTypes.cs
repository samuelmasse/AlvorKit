namespace AlvorKit;

/// <summary>Describes intended CPU and GPU access patterns for a Vulkan memory allocation.</summary>
public enum VulkanMemoryUsage
{
    /// <summary>Device-local VRAM not directly mapped to the CPU (textures, static meshes, depth buffers).</summary>
    GpuOnly,

    /// <summary>Host-visible, host-coherent memory optimized for CPU-to-GPU uploads (staging buffers, per-frame dynamic vertices).</summary>
    CpuToGpu,

    /// <summary>Host-visible, host-cached memory optimized for GPU-to-CPU readbacks (screenshots, queries).</summary>
    GpuToCpu,
}

/// <summary>Represents one allocated slice inside a Vulkan <see cref="VkDeviceMemory"/> block.</summary>
public readonly record struct VulkanAllocation(
    VkDeviceMemory Memory,
    ulong Offset,
    ulong Size,
    nint MappedPointer,
    int BlockId,
    bool IsDedicated)
{
    /// <summary>Gets whether this allocation handle is empty.</summary>
    public bool IsNull => Memory.IsNull;
}

/// <summary>Pairs a Vulkan buffer handle with its backing VRAM sub-allocation.</summary>
public readonly record struct VulkanBuffer(VkBuffer Buffer, VulkanAllocation Allocation, ulong Size)
{
    /// <summary>Gets the persistently mapped CPU pointer when host-visible, or zero for GPU-only buffers.</summary>
    public nint MappedPointer => Allocation.MappedPointer;

    /// <summary>Gets whether this buffer handle is null.</summary>
    public bool IsNull => Buffer.IsNull;
}

/// <summary>Pairs a Vulkan image handle with its backing VRAM sub-allocation and format metadata.</summary>
public readonly record struct VulkanImage(VkImage Image, VulkanAllocation Allocation, VkFormat Format, VkExtent3D Extent)
{
    /// <summary>Gets whether this image handle is null.</summary>
    public bool IsNull => Image.IsNull;
}
