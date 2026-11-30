namespace AlvorKit;

/// <summary>Root DI-scoped Vulkan resource ownership layer shared across the running game.</summary>
[Root]
public class RootVk(
    Vk vk,
    VkPhysicalDevice physicalDevice,
    VkDevice device,
    VulkanMemoryAllocator allocator,
    VulkanDeferredDeletionQueue deletions)
    : VkLayer(vk, physicalDevice, device, allocator, deletions);
