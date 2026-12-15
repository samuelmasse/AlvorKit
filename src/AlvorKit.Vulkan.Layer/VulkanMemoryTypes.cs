namespace AlvorKit;

/// <summary>Pure helpers for querying physical-device memory properties and selecting Vulkan memory types.</summary>
internal static unsafe class VulkanMemoryTypes
{
    /// <summary>Reads memory heap and type properties from <paramref name="physicalDevice"/>.</summary>
    internal static VkPhysicalDeviceMemoryProperties QueryProperties(Vk vk, VkPhysicalDevice physicalDevice)
    {
        VkPhysicalDeviceMemoryProperties props = default;
        vk.GetPhysicalDeviceMemoryProperties(physicalDevice, &props);
        return props;
    }

    /// <summary>Selects the best memory type index matching <paramref name="memoryTypeBits"/> and <paramref name="usage"/>.</summary>
    internal static uint FindIndex(
        in VkPhysicalDeviceMemoryProperties memoryProperties,
        uint memoryTypeBits,
        VulkanMemoryUsage usage)
    {
        var hostCoherent = VkMemoryPropertyFlags.HostVisible | VkMemoryPropertyFlags.HostCoherent;
        var (preferred, required) = usage switch
        {
            VulkanMemoryUsage.GpuOnly => (VkMemoryPropertyFlags.DeviceLocal, VkMemoryPropertyFlags.DeviceLocal),
            VulkanMemoryUsage.CpuToGpu => (hostCoherent, hostCoherent),
            VulkanMemoryUsage.GpuToCpu => (hostCoherent | VkMemoryPropertyFlags.HostCached, hostCoherent),
            _ => throw new ArgumentOutOfRangeException(nameof(usage), usage, null),
        };

        if (TryFind(memoryProperties, memoryTypeBits, preferred, out var preferredIndex))
            return preferredIndex;

        if (TryFind(memoryProperties, memoryTypeBits, required, out var requiredIndex))
            return requiredIndex;

        if (TryFind(memoryProperties, memoryTypeBits, VkMemoryPropertyFlags.None, out var fallbackIndex))
            return fallbackIndex;

        throw new InvalidOperationException(
            $"No compatible Vulkan memory type found for usage {usage} and bits 0x{memoryTypeBits:X}.");
    }

    private static bool TryFind(
        in VkPhysicalDeviceMemoryProperties memoryProperties,
        uint memoryTypeBits,
        VkMemoryPropertyFlags flags,
        out uint index)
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
}
