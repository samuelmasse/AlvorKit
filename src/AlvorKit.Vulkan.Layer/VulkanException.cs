namespace AlvorKit;

/// <summary>Thrown when a native Vulkan API call returns a failure <see cref="VkResult"/>.</summary>
public class VulkanException(string operation, VkResult result)
    : Exception($"{operation} failed with Vulkan result {result} ({(int)result}).")
{
    /// <summary>Gets the native Vulkan failure code.</summary>
    public VkResult Result => result;
}

/// <summary>Convenience helpers for validating Vulkan return codes.</summary>
public static class VkResultExtensions
{
    /// <summary>Throws <see cref="VulkanException"/> when <paramref name="result"/> is not <see cref="VkResult.Success"/>.</summary>
    public static void EnsureSuccess(this VkResult result, string operation)
    {
        if (result != VkResult.Success)
            throw new VulkanException(operation, result);
    }
}
