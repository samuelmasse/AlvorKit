namespace AlvorKit;

/// <summary>Live Vulkan handle counts owned directly by one <see cref="VkLayer"/>.</summary>
/// <param name="Buffers">Live tracked Vulkan buffers.</param>
/// <param name="Images">Live tracked Vulkan images.</param>
/// <param name="ImageViews">Live tracked Vulkan image views.</param>
/// <param name="Samplers">Live tracked Vulkan samplers.</param>
/// <param name="ShaderModules">Live tracked Vulkan shader modules.</param>
/// <param name="Pipelines">Live tracked Vulkan pipelines.</param>
/// <param name="PipelineLayouts">Live tracked Vulkan pipeline layouts.</param>
/// <param name="DescriptorSetLayouts">Live tracked Vulkan descriptor set layouts.</param>
/// <param name="DescriptorPools">Live tracked Vulkan descriptor pools.</param>
/// <param name="CommandPools">Live tracked Vulkan command pools.</param>
/// <param name="Fences">Live tracked Vulkan fences.</param>
/// <param name="Semaphores">Live tracked Vulkan semaphores.</param>
public readonly record struct VulkanLayerResourceCounts(
    int Buffers,
    int Images,
    int ImageViews,
    int Samplers,
    int ShaderModules,
    int Pipelines,
    int PipelineLayouts,
    int DescriptorSetLayouts,
    int DescriptorPools,
    int CommandPools,
    int Fences,
    int Semaphores)
{
    /// <summary>Total number of live tracked Vulkan handles owned directly by the layer.</summary>
    public int Total => Buffers + Images + ImageViews + Samplers + ShaderModules + Pipelines + PipelineLayouts
        + DescriptorSetLayouts + DescriptorPools + CommandPools + Fences + Semaphores;
}
