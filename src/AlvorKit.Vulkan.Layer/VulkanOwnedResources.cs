namespace AlvorKit;

/// <summary>Creates, tracks, accounts for, and retires all Vulkan handles owned by one <see cref="VkLayer"/>.</summary>
internal unsafe class VulkanOwnedResources
{
    private ResourceHandles resources;
    private SyncHandles sync;

    /// <summary>Creates an empty handle registry for a Vulkan ownership layer.</summary>
    internal VulkanOwnedResources()
    {
        resources.Buffers = [];
        resources.Images = [];
        resources.ImageViews = [];
        resources.Samplers = [];
        resources.ShaderModules = [];
        resources.Pipelines = [];
        resources.PipelineLayouts = [];
        sync.DescriptorSetLayouts = [];
        sync.DescriptorPools = [];
        sync.CommandPools = [];
        sync.Fences = [];
        sync.Semaphores = [];
    }

    /// <summary>Creates, allocates, binds, and registers a Vulkan buffer.</summary>
    internal VulkanBuffer CreateBuffer(
        Vk vk,
        VkDevice device,
        VulkanMemoryAllocator allocator,
        ulong size,
        VkBufferUsageFlags usage,
        VulkanMemoryUsage memoryUsage)
    {
        var info = new VkBufferCreateInfo { Size = size, Usage = usage, SharingMode = VkSharingMode.Exclusive };
        VkBuffer handle = default;
        vk.CreateBuffer(device, &info, null, &handle).EnsureSuccess("vkCreateBuffer");

        VkMemoryRequirements requirements = default;
        vk.GetBufferMemoryRequirements(device, handle, &requirements);

        var allocation = allocator.Allocate(requirements, memoryUsage, isOptimalImage: false);
        var bindResult = vk.BindBufferMemory(device, handle, allocation.Memory, allocation.Offset);

        if (bindResult != VkResult.Success)
        {
            vk.DestroyBuffer(device, handle, null);
            allocator.Free(allocation);
            bindResult.EnsureSuccess("vkBindBufferMemory");
        }

        var buffer = new VulkanBuffer(handle, allocation, size);
        resources.Buffers.Add(buffer);
        return buffer;
    }

    /// <summary>Creates, allocates, binds, and registers a Vulkan image.</summary>
    internal VulkanImage CreateImage(
        Vk vk,
        VkDevice device,
        VulkanMemoryAllocator allocator,
        in VkImageCreateInfo info,
        VulkanMemoryUsage memoryUsage)
    {
        var copy = info;
        VkImage handle = default;
        vk.CreateImage(device, &copy, null, &handle).EnsureSuccess("vkCreateImage");

        VkMemoryRequirements requirements = default;
        vk.GetImageMemoryRequirements(device, handle, &requirements);

        var isOptimal = copy.Tiling == VkImageTiling.Optimal;
        var allocation = allocator.Allocate(requirements, memoryUsage, isOptimal);
        var bindResult = vk.BindImageMemory(device, handle, allocation.Memory, allocation.Offset);

        if (bindResult != VkResult.Success)
        {
            vk.DestroyImage(device, handle, null);
            allocator.Free(allocation);
            bindResult.EnsureSuccess("vkBindImageMemory");
        }

        var image = new VulkanImage(handle, allocation, copy.Format, copy.Extent);
        resources.Images.Add(image);
        return image;
    }

    /// <summary>Creates and registers a Vulkan shader module from SPIR-V bytecode.</summary>
    internal VkShaderModule CreateShaderModule(Vk vk, VkDevice device, ReadOnlySpan<byte> spirv)
    {
        if (spirv.Length == 0 || (spirv.Length & 3) != 0)
            throw new ArgumentException("SPIR-V bytecode length must be a positive multiple of 4 bytes.", nameof(spirv));

        VkShaderModule module = default;

        fixed (byte* ptr = spirv)
        {
            var info = new VkShaderModuleCreateInfo { CodeSize = (nuint)spirv.Length, PCode = (uint*)ptr };
            vk.CreateShaderModule(device, &info, null, &module).EnsureSuccess("vkCreateShaderModule");
        }

        resources.ShaderModules.Add(module);
        return module;
    }

    /// <summary>Registers a created image view for deferred teardown.</summary>
    internal void Track(VkImageView view) => resources.ImageViews.Add(view);
    /// <summary>Registers a created sampler for deferred teardown.</summary>
    internal void Track(VkSampler sampler) => resources.Samplers.Add(sampler);
    /// <summary>Registers a created pipeline for deferred teardown.</summary>
    internal void Track(VkPipeline pipeline) => resources.Pipelines.Add(pipeline);
    /// <summary>Registers a created pipeline layout for deferred teardown.</summary>
    internal void Track(VkPipelineLayout layout) => resources.PipelineLayouts.Add(layout);
    /// <summary>Registers a created descriptor set layout for deferred teardown.</summary>
    internal void Track(VkDescriptorSetLayout layout) => sync.DescriptorSetLayouts.Add(layout);
    /// <summary>Registers a created descriptor pool for deferred teardown.</summary>
    internal void Track(VkDescriptorPool pool) => sync.DescriptorPools.Add(pool);
    /// <summary>Registers a created command pool for deferred teardown.</summary>
    internal void Track(VkCommandPool pool) => sync.CommandPools.Add(pool);
    /// <summary>Registers a created fence for deferred teardown.</summary>
    internal void Track(VkFence fence) => sync.Fences.Add(fence);
    /// <summary>Registers a created semaphore for deferred teardown.</summary>
    internal void Track(VkSemaphore semaphore) => sync.Semaphores.Add(semaphore);

    /// <summary>Removes a tracked buffer and enqueues it for deferred deletion if owned.</summary>
    internal void Retire(VulkanBuffer buffer, VulkanDeferredDeletionQueue deletions)
    {
        if (resources.Buffers.Remove(buffer))
            deletions.Enqueue(buffer);
    }

    /// <summary>Removes a tracked image and enqueues it for deferred deletion if owned.</summary>
    internal void Retire(VulkanImage image, VulkanDeferredDeletionQueue deletions)
    {
        if (resources.Images.Remove(image))
            deletions.Enqueue(image);
    }

    /// <summary>Removes a tracked image view and enqueues it for deferred deletion if owned.</summary>
    internal void Retire(VkImageView view, VulkanDeferredDeletionQueue deletions)
    {
        if (resources.ImageViews.Remove(view))
            deletions.Enqueue(view);
    }

    /// <summary>Removes a tracked sampler and enqueues it for deferred deletion if owned.</summary>
    internal void Retire(VkSampler sampler, VulkanDeferredDeletionQueue deletions)
    {
        if (resources.Samplers.Remove(sampler))
            deletions.Enqueue(sampler);
    }

    /// <summary>Removes a tracked shader module and enqueues it for deferred deletion if owned.</summary>
    internal void Retire(VkShaderModule module, VulkanDeferredDeletionQueue deletions)
    {
        if (resources.ShaderModules.Remove(module))
            deletions.Enqueue(module);
    }

    /// <summary>Removes a tracked pipeline and enqueues it for deferred deletion if owned.</summary>
    internal void Retire(VkPipeline pipeline, VulkanDeferredDeletionQueue deletions)
    {
        if (resources.Pipelines.Remove(pipeline))
            deletions.Enqueue(pipeline);
    }

    /// <summary>Returns counts of all live tracked Vulkan handles owned directly by this registry.</summary>
    internal VulkanLayerResourceCounts GetResourceCounts() => new(
        resources.Buffers.Count,
        resources.Images.Count,
        resources.ImageViews.Count,
        resources.Samplers.Count,
        resources.ShaderModules.Count,
        resources.Pipelines.Count,
        resources.PipelineLayouts.Count,
        sync.DescriptorSetLayouts.Count,
        sync.DescriptorPools.Count,
        sync.CommandPools.Count,
        sync.Fences.Count,
        sync.Semaphores.Count);

    /// <summary>Adds live buffer and image memory bytes and object counts into caller-owned totals.</summary>
    internal void AccumulateMemoryUsage(
        ref ulong deviceBuffers,
        ref ulong deviceImages,
        ref ulong hostBuffers,
        ref ulong hostImages,
        ref int bufferCount,
        ref int imageCount)
    {
        for (var i = 0; i < resources.Buffers.Count; i++)
        {
            var alloc = resources.Buffers[i].Allocation;
            bufferCount++;

            if (alloc.MappedPointer != 0)
                hostBuffers += alloc.Size;
            else deviceBuffers += alloc.Size;
        }

        for (var i = 0; i < resources.Images.Count; i++)
        {
            var alloc = resources.Images[i].Allocation;
            imageCount++;

            if (alloc.MappedPointer != 0)
                hostImages += alloc.Size;
            else deviceImages += alloc.Size;
        }
    }

    /// <summary>Enqueues all tracked handles in safe dependency order and clears all lists.</summary>
    internal void RetireAll(VulkanDeferredDeletionQueue deletions)
    {
        foreach (var item in resources.Pipelines) deletions.Enqueue(item);
        foreach (var item in resources.PipelineLayouts) deletions.Enqueue(item);
        foreach (var item in resources.ShaderModules) deletions.Enqueue(item);
        foreach (var item in sync.DescriptorPools) deletions.Enqueue(item);
        foreach (var item in sync.DescriptorSetLayouts) deletions.Enqueue(item);
        foreach (var item in resources.ImageViews) deletions.Enqueue(item);
        foreach (var item in resources.Samplers) deletions.Enqueue(item);
        foreach (var item in resources.Images) deletions.Enqueue(item);
        foreach (var item in resources.Buffers) deletions.Enqueue(item);
        foreach (var item in sync.CommandPools) deletions.Enqueue(item);
        foreach (var item in sync.Fences) deletions.Enqueue(item);
        foreach (var item in sync.Semaphores) deletions.Enqueue(item);

        resources.Pipelines.Clear();
        resources.PipelineLayouts.Clear();
        resources.ShaderModules.Clear();
        sync.DescriptorPools.Clear();
        sync.DescriptorSetLayouts.Clear();
        resources.ImageViews.Clear();
        resources.Samplers.Clear();
        resources.Images.Clear();
        resources.Buffers.Clear();
        sync.CommandPools.Clear();
        sync.Fences.Clear();
        sync.Semaphores.Clear();
    }

    private struct ResourceHandles
    {
        public List<VulkanBuffer> Buffers;
        public List<VulkanImage> Images;
        public List<VkImageView> ImageViews;
        public List<VkSampler> Samplers;
        public List<VkShaderModule> ShaderModules;
        public List<VkPipeline> Pipelines;
        public List<VkPipelineLayout> PipelineLayouts;
    }

    private struct SyncHandles
    {
        public List<VkDescriptorSetLayout> DescriptorSetLayouts;
        public List<VkDescriptorPool> DescriptorPools;
        public List<VkCommandPool> CommandPools;
        public List<VkFence> Fences;
        public List<VkSemaphore> Semaphores;
    }
}
