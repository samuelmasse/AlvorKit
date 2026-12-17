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
    private readonly VulkanOwnedResources owned = new();
    private bool disposed;

    /// <summary>Gets the optional parent ownership layer, or <see langword="null"/> for a root layer.</summary>
    public VkLayer? Parent => parent;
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

    /// <summary>Returns live tracked Vulkan handle counts owned directly by this layer.</summary>
    public VulkanLayerResourceCounts GetResourceCounts() => owned.GetResourceCounts();

    /// <summary>Computes live Vulkan buffer and image bytes owned directly by this layer.</summary>
    public VulkanLayerMemoryUsage GetMemoryUsage() => GetMemoryUsage(false);

    /// <summary>Computes live Vulkan buffer and image bytes owned by this layer, optionally including all child layers.</summary>
    public VulkanLayerMemoryUsage GetMemoryUsage(bool includeChildren)
    {
        ulong devBuf = 0;
        ulong devImg = 0;
        ulong hostBuf = 0;
        ulong hostImg = 0;
        var bufCount = 0;
        var imgCount = 0;
        AccumulateMemoryUsage(includeChildren, ref devBuf, ref devImg, ref hostBuf, ref hostImg, ref bufCount, ref imgCount);
        return new(devBuf, devImg, hostBuf, hostImg, bufCount, imgCount);
    }

    /// <summary>Creates, allocates, binds, and tracks a Vulkan buffer.</summary>
    public VulkanBuffer CreateBuffer(ulong size, VkBufferUsageFlags usage, VulkanMemoryUsage memoryUsage)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        return owned.CreateBuffer(Vk, Device, Allocator, size, usage, memoryUsage);
    }

    /// <summary>Creates, allocates, binds, and tracks a Vulkan image.</summary>
    public VulkanImage CreateImage(in VkImageCreateInfo info, VulkanMemoryUsage memoryUsage)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        return owned.CreateImage(Vk, Device, Allocator, info, memoryUsage);
    }

    /// <summary>Creates and tracks a Vulkan image view.</summary>
    public VkImageView CreateImageView(in VkImageViewCreateInfo info)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        var copy = info;
        VkImageView view = default;
        Vk.CreateImageView(Device, &copy, null, &view).EnsureSuccess("vkCreateImageView");
        owned.Track(view);
        return view;
    }

    /// <summary>Creates and tracks a Vulkan sampler.</summary>
    public VkSampler CreateSampler(in VkSamplerCreateInfo info)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        var copy = info;
        VkSampler sampler = default;
        Vk.CreateSampler(Device, &copy, null, &sampler).EnsureSuccess("vkCreateSampler");
        owned.Track(sampler);
        return sampler;
    }

    /// <summary>Creates and tracks a Vulkan shader module from compiled SPIR-V bytecode.</summary>
    public VkShaderModule CreateShaderModule(ReadOnlySpan<byte> spirv)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        return owned.CreateShaderModule(Vk, Device, spirv);
    }

    /// <summary>Creates and tracks a Vulkan descriptor set layout.</summary>
    public VkDescriptorSetLayout CreateDescriptorSetLayout(in VkDescriptorSetLayoutCreateInfo info)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        var copy = info;
        VkDescriptorSetLayout layout = default;
        Vk.CreateDescriptorSetLayout(Device, &copy, null, &layout).EnsureSuccess("vkCreateDescriptorSetLayout");
        owned.Track(layout);
        return layout;
    }

    /// <summary>Creates and tracks a Vulkan descriptor pool.</summary>
    public VkDescriptorPool CreateDescriptorPool(in VkDescriptorPoolCreateInfo info)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        var copy = info;
        VkDescriptorPool pool = default;
        Vk.CreateDescriptorPool(Device, &copy, null, &pool).EnsureSuccess("vkCreateDescriptorPool");
        owned.Track(pool);
        return pool;
    }

    /// <summary>Creates and tracks a Vulkan pipeline layout.</summary>
    public VkPipelineLayout CreatePipelineLayout(in VkPipelineLayoutCreateInfo info)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        var copy = info;
        VkPipelineLayout layout = default;
        Vk.CreatePipelineLayout(Device, &copy, null, &layout).EnsureSuccess("vkCreatePipelineLayout");
        owned.Track(layout);
        return layout;
    }

    /// <summary>Creates and tracks a Vulkan graphics pipeline.</summary>
    public VkPipeline CreateGraphicsPipeline(in VkGraphicsPipelineCreateInfo info)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        var copy = info;
        VkPipeline pipeline = default;
        Vk.CreateGraphicsPipelines(Device, VkPipelineCache.Null, 1, &copy, null, &pipeline)
            .EnsureSuccess("vkCreateGraphicsPipelines");
        owned.Track(pipeline);
        return pipeline;
    }

    /// <summary>Creates and tracks a Vulkan compute pipeline.</summary>
    public VkPipeline CreateComputePipeline(in VkComputePipelineCreateInfo info)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        var copy = info;
        VkPipeline pipeline = default;
        Vk.CreateComputePipelines(Device, VkPipelineCache.Null, 1, &copy, null, &pipeline)
            .EnsureSuccess("vkCreateComputePipelines");
        owned.Track(pipeline);
        return pipeline;
    }

    /// <summary>Creates and tracks a Vulkan command pool.</summary>
    public VkCommandPool CreateCommandPool(uint queueFamilyIndex, VkCommandPoolCreateFlags flags)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        var info = new VkCommandPoolCreateInfo { QueueFamilyIndex = queueFamilyIndex, Flags = flags };
        VkCommandPool pool = default;
        Vk.CreateCommandPool(Device, &info, null, &pool).EnsureSuccess("vkCreateCommandPool");
        owned.Track(pool);
        return pool;
    }

    /// <summary>Creates and tracks a Vulkan fence.</summary>
    public VkFence CreateFence(bool signaled)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        var info = new VkFenceCreateInfo { Flags = signaled ? VkFenceCreateFlags.Signaled : VkFenceCreateFlags.None };
        VkFence fence = default;
        Vk.CreateFence(Device, &info, null, &fence).EnsureSuccess("vkCreateFence");
        owned.Track(fence);
        return fence;
    }

    /// <summary>Creates and tracks a Vulkan binary semaphore.</summary>
    public VkSemaphore CreateSemaphore()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        var info = new VkSemaphoreCreateInfo();
        VkSemaphore semaphore = default;
        Vk.CreateSemaphore(Device, &info, null, &semaphore).EnsureSuccess("vkCreateSemaphore");
        owned.Track(semaphore);
        return semaphore;
    }

    /// <summary>Retires a tracked buffer early via the deferred deletion queue.</summary>
    public void Retire(VulkanBuffer buffer) => owned.Retire(buffer, Deletions);

    /// <summary>Retires a tracked image early via the deferred deletion queue.</summary>
    public void Retire(VulkanImage image) => owned.Retire(image, Deletions);

    /// <summary>Retires a tracked image view early via the deferred deletion queue.</summary>
    public void Retire(VkImageView view) => owned.Retire(view, Deletions);

    /// <summary>Retires a tracked sampler early via the deferred deletion queue.</summary>
    public void Retire(VkSampler sampler) => owned.Retire(sampler, Deletions);

    /// <summary>Retires a tracked shader module early via the deferred deletion queue.</summary>
    public void Retire(VkShaderModule module) => owned.Retire(module, Deletions);

    /// <summary>Retires a tracked pipeline early via the deferred deletion queue.</summary>
    public void Retire(VkPipeline pipeline) => owned.Retire(pipeline, Deletions);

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

    private void AccumulateMemoryUsage(
        bool includeChildren,
        ref ulong devBuf,
        ref ulong devImg,
        ref ulong hostBuf,
        ref ulong hostImg,
        ref int bufCount,
        ref int imgCount)
    {
        owned.AccumulateMemoryUsage(ref devBuf, ref devImg, ref hostBuf, ref hostImg, ref bufCount, ref imgCount);

        if (!includeChildren)
            return;

        for (var i = 0; i < children.Count; i++)
            children[i].AccumulateMemoryUsage(true, ref devBuf, ref devImg, ref hostBuf, ref hostImg, ref bufCount, ref imgCount);
    }

    private readonly record struct VkContext(
        Vk Vk,
        VkPhysicalDevice PhysicalDevice,
        VkDevice Device,
        VulkanMemoryAllocator Allocator,
        VulkanDeferredDeletionQueue Deletions);
}
