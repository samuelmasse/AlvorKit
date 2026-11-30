namespace AlvorKit;

/// <summary>
/// Hierarchical DI-scope resource owner for Vulkan buffers, images, views, samplers, pipelines, and descriptors.
/// Disposing a layer disposes its child layers first and retires all owned resources through the shared deferred deletion queue.
/// Hot-path <c>vkCmd*</c> recording executes directly on <see cref="Vk"/> with zero wrapper overhead.
/// </summary>
public unsafe class VkLayer : IDisposable
{
    private readonly VkContext context;
    private readonly VkLayer? parent;
    private readonly List<VkLayer> children = [];
    private readonly OwnedResources owned = new();
    private bool disposed;

    /// <summary>Gets the native Vulkan command surface for direct command-buffer recording.</summary>
    public Vk Vk => context.Vk;

    /// <summary>Gets the selected physical GPU device handle.</summary>
    public VkPhysicalDevice PhysicalDevice => context.PhysicalDevice;

    /// <summary>Gets the active logical Vulkan device handle.</summary>
    public VkDevice Device => context.Device;

    /// <summary>Gets the shared VRAM slab allocator.</summary>
    public VulkanMemoryAllocator Allocator => context.Allocator;

    /// <summary>Gets the shared frame-in-flight deferred deletion queue.</summary>
    public VulkanDeferredDeletionQueue Deletions => context.Deletions;

    /// <summary>Creates a root Vulkan ownership layer bound to a live logical device.</summary>
    public VkLayer(
        Vk vk,
        VkPhysicalDevice physicalDevice,
        VkDevice device,
        VulkanMemoryAllocator allocator,
        VulkanDeferredDeletionQueue deletions)
    {
        context = new(vk, physicalDevice, device, allocator, deletions);
    }

    /// <summary>Creates a child Vulkan ownership layer attached to <paramref name="parent"/>.</summary>
    public VkLayer(VkLayer parent)
    {
        ArgumentNullException.ThrowIfNull(parent);
        ObjectDisposedException.ThrowIf(parent.disposed, parent);
        this.parent = parent;
        context = parent.context;
        parent.children.Add(this);
    }

    /// <summary>Creates, allocates, binds, and tracks a Vulkan buffer.</summary>
    public VulkanBuffer CreateBuffer(ulong size, VkBufferUsageFlags usage, VulkanMemoryUsage memoryUsage)
    {
        ObjectDisposedException.ThrowIf(disposed, this);

        var info = new VkBufferCreateInfo
        {
            Size = size,
            Usage = usage,
            SharingMode = VkSharingMode.Exclusive,
        };

        VkBuffer handle = default;
        Vk.CreateBuffer(Device, &info, null, &handle).EnsureSuccess("vkCreateBuffer");

        VkMemoryRequirements requirements = default;
        Vk.GetBufferMemoryRequirements(Device, handle, &requirements);

        var allocation = Allocator.Allocate(requirements, memoryUsage, isOptimalImage: false);
        var bindResult = Vk.BindBufferMemory(Device, handle, allocation.Memory, allocation.Offset);

        if (bindResult != VkResult.Success)
        {
            Vk.DestroyBuffer(Device, handle, null);
            Allocator.Free(allocation);
            bindResult.EnsureSuccess("vkBindBufferMemory");
        }

        var buffer = new VulkanBuffer(handle, allocation, size);
        owned.Buffers.Add(buffer);
        return buffer;
    }

    /// <summary>Creates, allocates, binds, and tracks a Vulkan image.</summary>
    public VulkanImage CreateImage(in VkImageCreateInfo info, VulkanMemoryUsage memoryUsage)
    {
        ObjectDisposedException.ThrowIf(disposed, this);

        var copy = info;
        VkImage handle = default;
        Vk.CreateImage(Device, &copy, null, &handle).EnsureSuccess("vkCreateImage");

        VkMemoryRequirements requirements = default;
        Vk.GetImageMemoryRequirements(Device, handle, &requirements);

        var isOptimal = copy.Tiling == VkImageTiling.Optimal;
        var allocation = Allocator.Allocate(requirements, memoryUsage, isOptimal);
        var bindResult = Vk.BindImageMemory(Device, handle, allocation.Memory, allocation.Offset);

        if (bindResult != VkResult.Success)
        {
            Vk.DestroyImage(Device, handle, null);
            Allocator.Free(allocation);
            bindResult.EnsureSuccess("vkBindImageMemory");
        }

        var image = new VulkanImage(handle, allocation, copy.Format, copy.Extent);
        owned.Images.Add(image);
        return image;
    }

    /// <summary>Creates and tracks a Vulkan image view.</summary>
    public VkImageView CreateImageView(in VkImageViewCreateInfo info)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        var copy = info;
        VkImageView view = default;
        Vk.CreateImageView(Device, &copy, null, &view).EnsureSuccess("vkCreateImageView");
        owned.ImageViews.Add(view);
        return view;
    }

    /// <summary>Creates and tracks a Vulkan sampler.</summary>
    public VkSampler CreateSampler(in VkSamplerCreateInfo info)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        var copy = info;
        VkSampler sampler = default;
        Vk.CreateSampler(Device, &copy, null, &sampler).EnsureSuccess("vkCreateSampler");
        owned.Samplers.Add(sampler);
        return sampler;
    }

    /// <summary>Creates and tracks a Vulkan shader module from compiled SPIR-V bytecode.</summary>
    public VkShaderModule CreateShaderModule(ReadOnlySpan<byte> spirv)
    {
        ObjectDisposedException.ThrowIf(disposed, this);

        if (spirv.Length == 0 || (spirv.Length & 3) != 0)
            throw new ArgumentException("SPIR-V bytecode length must be a positive multiple of 4 bytes.", nameof(spirv));

        VkShaderModule module = default;

        fixed (byte* ptr = spirv)
        {
            var info = new VkShaderModuleCreateInfo
            {
                CodeSize = (nuint)spirv.Length,
                PCode = (uint*)ptr,
            };
            Vk.CreateShaderModule(Device, &info, null, &module).EnsureSuccess("vkCreateShaderModule");
        }

        owned.ShaderModules.Add(module);
        return module;
    }

    /// <summary>Creates and tracks a Vulkan descriptor set layout.</summary>
    public VkDescriptorSetLayout CreateDescriptorSetLayout(in VkDescriptorSetLayoutCreateInfo info)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        var copy = info;
        VkDescriptorSetLayout layout = default;
        Vk.CreateDescriptorSetLayout(Device, &copy, null, &layout).EnsureSuccess("vkCreateDescriptorSetLayout");
        owned.DescriptorSetLayouts.Add(layout);
        return layout;
    }

    /// <summary>Creates and tracks a Vulkan descriptor pool.</summary>
    public VkDescriptorPool CreateDescriptorPool(in VkDescriptorPoolCreateInfo info)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        var copy = info;
        VkDescriptorPool pool = default;
        Vk.CreateDescriptorPool(Device, &copy, null, &pool).EnsureSuccess("vkCreateDescriptorPool");
        owned.DescriptorPools.Add(pool);
        return pool;
    }

    /// <summary>Creates and tracks a Vulkan pipeline layout.</summary>
    public VkPipelineLayout CreatePipelineLayout(in VkPipelineLayoutCreateInfo info)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        var copy = info;
        VkPipelineLayout layout = default;
        Vk.CreatePipelineLayout(Device, &copy, null, &layout).EnsureSuccess("vkCreatePipelineLayout");
        owned.PipelineLayouts.Add(layout);
        return layout;
    }

    /// <summary>Creates and tracks a Vulkan graphics pipeline.</summary>
    public VkPipeline CreateGraphicsPipeline(in VkGraphicsPipelineCreateInfo info)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        var copy = info;
        VkPipeline pipeline = default;
        Vk.CreateGraphicsPipelines(Device, VkPipelineCache.Null, 1, &copy, null, &pipeline).EnsureSuccess("vkCreateGraphicsPipelines");
        owned.Pipelines.Add(pipeline);
        return pipeline;
    }

    /// <summary>Creates and tracks a Vulkan command pool.</summary>
    public VkCommandPool CreateCommandPool(uint queueFamilyIndex, VkCommandPoolCreateFlags flags)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        var info = new VkCommandPoolCreateInfo
        {
            QueueFamilyIndex = queueFamilyIndex,
            Flags = flags,
        };
        VkCommandPool pool = default;
        Vk.CreateCommandPool(Device, &info, null, &pool).EnsureSuccess("vkCreateCommandPool");
        owned.CommandPools.Add(pool);
        return pool;
    }

    /// <summary>Creates and tracks a Vulkan fence.</summary>
    public VkFence CreateFence(bool signaled)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        var info = new VkFenceCreateInfo
        {
            Flags = signaled ? VkFenceCreateFlags.Signaled : VkFenceCreateFlags.None,
        };
        VkFence fence = default;
        Vk.CreateFence(Device, &info, null, &fence).EnsureSuccess("vkCreateFence");
        owned.Fences.Add(fence);
        return fence;
    }

    /// <summary>Creates and tracks a Vulkan binary semaphore.</summary>
    public VkSemaphore CreateSemaphore()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        var info = new VkSemaphoreCreateInfo();
        VkSemaphore semaphore = default;
        Vk.CreateSemaphore(Device, &info, null, &semaphore).EnsureSuccess("vkCreateSemaphore");
        owned.Semaphores.Add(semaphore);
        return semaphore;
    }

    /// <summary>Retires a tracked buffer early via the deferred deletion queue.</summary>
    public void Retire(VulkanBuffer buffer)
    {
        if (owned.Buffers.Remove(buffer))
            Deletions.Enqueue(buffer);
    }

    /// <summary>Retires a tracked image early via the deferred deletion queue.</summary>
    public void Retire(VulkanImage image)
    {
        if (owned.Images.Remove(image))
            Deletions.Enqueue(image);
    }

    /// <summary>Retires a tracked image view early via the deferred deletion queue.</summary>
    public void Retire(VkImageView view)
    {
        if (owned.ImageViews.Remove(view))
            Deletions.Enqueue(view);
    }

    /// <summary>Retires a tracked sampler early via the deferred deletion queue.</summary>
    public void Retire(VkSampler sampler)
    {
        if (owned.Samplers.Remove(sampler))
            Deletions.Enqueue(sampler);
    }

    /// <summary>Retires a tracked shader module early via the deferred deletion queue.</summary>
    public void Retire(VkShaderModule module)
    {
        if (owned.ShaderModules.Remove(module))
            Deletions.Enqueue(module);
    }

    /// <summary>Retires a tracked pipeline early via the deferred deletion queue.</summary>
    public void Retire(VkPipeline pipeline)
    {
        if (owned.Pipelines.Remove(pipeline))
            Deletions.Enqueue(pipeline);
    }

    /// <summary>Disposes all child scopes and retires every resource owned by this layer.</summary>
    public void Dispose()
    {
        if (disposed)
            return;

        disposed = true;

        for (var i = children.Count - 1; i >= 0; i--)
            children[i].Dispose();

        children.Clear();
        parent?.children.Remove(this);
        owned.RetireAll(Deletions);
    }

    private readonly record struct VkContext(
        Vk Vk,
        VkPhysicalDevice PhysicalDevice,
        VkDevice Device,
        VulkanMemoryAllocator Allocator,
        VulkanDeferredDeletionQueue Deletions);

    private class OwnedResources
    {
        internal readonly List<VulkanBuffer> Buffers = [];
        internal readonly List<VulkanImage> Images = [];
        internal readonly List<VkImageView> ImageViews = [];
        internal readonly List<VkSampler> Samplers = [];
        internal readonly List<VkShaderModule> ShaderModules = [];
        internal readonly List<VkPipeline> Pipelines = [];
        internal readonly List<VkPipelineLayout> PipelineLayouts = [];
        internal readonly List<VkDescriptorSetLayout> DescriptorSetLayouts = [];
        internal readonly List<VkDescriptorPool> DescriptorPools = [];
        internal readonly List<VkCommandPool> CommandPools = [];
        internal readonly List<VkFence> Fences = [];
        internal readonly List<VkSemaphore> Semaphores = [];

        internal void RetireAll(VulkanDeferredDeletionQueue deletions)
        {
            foreach (var item in Pipelines) deletions.Enqueue(item);
            foreach (var item in PipelineLayouts) deletions.Enqueue(item);
            foreach (var item in ShaderModules) deletions.Enqueue(item);
            foreach (var item in DescriptorPools) deletions.Enqueue(item);
            foreach (var item in DescriptorSetLayouts) deletions.Enqueue(item);
            foreach (var item in ImageViews) deletions.Enqueue(item);
            foreach (var item in Samplers) deletions.Enqueue(item);
            foreach (var item in Images) deletions.Enqueue(item);
            foreach (var item in Buffers) deletions.Enqueue(item);
            foreach (var item in CommandPools) deletions.Enqueue(item);
            foreach (var item in Fences) deletions.Enqueue(item);
            foreach (var item in Semaphores) deletions.Enqueue(item);

            Pipelines.Clear();
            PipelineLayouts.Clear();
            ShaderModules.Clear();
            DescriptorPools.Clear();
            DescriptorSetLayouts.Clear();
            ImageViews.Clear();
            Samplers.Clear();
            Images.Clear();
            Buffers.Clear();
            CommandPools.Clear();
            Fences.Clear();
            Semaphores.Clear();
        }
    }
}
