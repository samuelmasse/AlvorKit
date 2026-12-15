namespace AlvorKit;

/// <summary>Snapshot of live native Vulkan memory allocations tracked by <see cref="VulkanMemoryAllocator"/>.</summary>
/// <param name="DeviceAllocatedBytes">Total bytes reserved in device-only slabs and dedicated blocks.</param>
/// <param name="DeviceUsedBytes">Total bytes currently sub-allocated for live device-only buffers and images.</param>
/// <param name="HostAllocatedBytes">Total bytes reserved in host-visible mapped slabs and dedicated blocks.</param>
/// <param name="HostUsedBytes">Total bytes currently sub-allocated for live host-visible buffers.</param>
/// <param name="SlabCount">Number of live pooled sub-allocation slabs.</param>
/// <param name="DedicatedCount">Number of live dedicated oversized memory blocks.</param>
public readonly record struct VulkanMemoryStats(
    ulong DeviceAllocatedBytes,
    ulong DeviceUsedBytes,
    ulong HostAllocatedBytes,
    ulong HostUsedBytes,
    int SlabCount,
    int DedicatedCount);
