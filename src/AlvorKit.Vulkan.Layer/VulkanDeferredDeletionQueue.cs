namespace AlvorKit;

/// <summary>
/// Retires Vulkan GPU handles and memory sub-allocations after frames in flight complete so live command buffers never reference freed objects.
/// </summary>
public unsafe class VulkanDeferredDeletionQueue
{
    private readonly Vk vk;
    private readonly VkDevice device;
    private readonly VulkanMemoryAllocator allocator;
    private readonly DeletionSlot[] slots;
    private readonly Lock sync = new();
    private int currentSlot;

    /// <summary>Gets the active frame slot index receiving newly retired resources.</summary>
    public int CurrentSlot
    {
        get
        {
            lock (sync)
                return currentSlot;
        }
    }

    /// <summary>Creates a deferred deletion ring sized for <paramref name="framesInFlight"/> concurrent frames.</summary>
    public VulkanDeferredDeletionQueue(Vk vk, VkDevice device, VulkanMemoryAllocator allocator, int framesInFlight)
    {
        if (framesInFlight < 1)
            throw new ArgumentOutOfRangeException(nameof(framesInFlight), "Frames in flight must be at least 1.");

        this.vk = vk;
        this.device = device;
        this.allocator = allocator;
        slots = new DeletionSlot[framesInFlight];

        for (var i = 0; i < framesInFlight; i++)
            slots[i] = new();
    }

    /// <summary>Switches to <paramref name="frameSlot"/> after its GPU fence has completed and destroys resources retired in that slot.</summary>
    public void BeginFrameSlot(int frameSlot)
    {
        var normalized = ((frameSlot % slots.Length) + slots.Length) % slots.Length;

        lock (sync)
        {
            currentSlot = normalized;
            DrainSlot(slots[currentSlot]);
        }
    }

    /// <summary>Destroys every queued resource across all slots (call only after <c>vkDeviceWaitIdle</c>).</summary>
    public void DrainAll()
    {
        lock (sync)
        {
            foreach (var slot in slots)
                DrainSlot(slot);
        }
    }

    /// <summary>Queues a buffer and its backing memory allocation for deferred destruction.</summary>
    public void Enqueue(VulkanBuffer buffer)
    {
        if (buffer.IsNull)
            return;

        lock (sync)
        {
            slots[currentSlot].Handles.Add(new(ResourceKind.Buffer, buffer.Buffer.Handle));

            if (!buffer.Allocation.IsNull)
                slots[currentSlot].Allocations.Add(buffer.Allocation);
        }
    }

    /// <summary>Queues an image and its backing memory allocation for deferred destruction.</summary>
    public void Enqueue(VulkanImage image)
    {
        if (image.IsNull)
            return;

        lock (sync)
        {
            slots[currentSlot].Handles.Add(new(ResourceKind.Image, image.Image.Handle));

            if (!image.Allocation.IsNull)
                slots[currentSlot].Allocations.Add(image.Allocation);
        }
    }

    /// <summary>Queues an image view for deferred destruction.</summary>
    public void Enqueue(VkImageView handle) => EnqueueHandle(ResourceKind.ImageView, handle.Handle);

    /// <summary>Queues a sampler for deferred destruction.</summary>
    public void Enqueue(VkSampler handle) => EnqueueHandle(ResourceKind.Sampler, handle.Handle);

    /// <summary>Queues a shader module for deferred destruction.</summary>
    public void Enqueue(VkShaderModule handle) => EnqueueHandle(ResourceKind.ShaderModule, handle.Handle);

    /// <summary>Queues a pipeline for deferred destruction.</summary>
    public void Enqueue(VkPipeline handle) => EnqueueHandle(ResourceKind.Pipeline, handle.Handle);

    /// <summary>Queues a pipeline layout for deferred destruction.</summary>
    public void Enqueue(VkPipelineLayout handle) => EnqueueHandle(ResourceKind.PipelineLayout, handle.Handle);

    /// <summary>Queues a descriptor set layout for deferred destruction.</summary>
    public void Enqueue(VkDescriptorSetLayout handle) => EnqueueHandle(ResourceKind.DescriptorSetLayout, handle.Handle);

    /// <summary>Queues a descriptor pool for deferred destruction.</summary>
    public void Enqueue(VkDescriptorPool handle) => EnqueueHandle(ResourceKind.DescriptorPool, handle.Handle);

    /// <summary>Queues a command pool for deferred destruction.</summary>
    public void Enqueue(VkCommandPool handle) => EnqueueHandle(ResourceKind.CommandPool, handle.Handle);

    /// <summary>Queues a fence for deferred destruction.</summary>
    public void Enqueue(VkFence handle) => EnqueueHandle(ResourceKind.Fence, handle.Handle);

    /// <summary>Queues a semaphore for deferred destruction.</summary>
    public void Enqueue(VkSemaphore handle) => EnqueueHandle(ResourceKind.Semaphore, handle.Handle);

    /// <summary>Queues a swapchain for deferred destruction.</summary>
    public void Enqueue(VkSwapchainKHR handle) => EnqueueHandle(ResourceKind.Swapchain, handle.Handle);

    /// <summary>Queues a raw memory allocation for deferred release.</summary>
    public void Enqueue(VulkanAllocation allocation)
    {
        if (allocation.IsNull)
            return;

        lock (sync)
            slots[currentSlot].Allocations.Add(allocation);
    }

    private void EnqueueHandle(ResourceKind kind, ulong rawHandle)
    {
        if (rawHandle == 0)
            return;

        lock (sync)
            slots[currentSlot].Handles.Add(new(kind, rawHandle));
    }

    private void DrainSlot(DeletionSlot slot)
    {
        // Destroy Vulkan objects before freeing their backing VRAM slabs.
        for (var i = slot.Handles.Count - 1; i >= 0; i--)
            DestroyHandle(slot.Handles[i]);

        slot.Handles.Clear();

        for (var i = slot.Allocations.Count - 1; i >= 0; i--)
            allocator.Free(slot.Allocations[i]);

        slot.Allocations.Clear();
    }

    private void DestroyHandle(QueuedHandle item)
    {
        switch (item.Kind)
        {
            case ResourceKind.Buffer:
                vk.DestroyBuffer(device, new(item.Handle), null);
                break;
            case ResourceKind.Image:
                vk.DestroyImage(device, new(item.Handle), null);
                break;
            case ResourceKind.ImageView:
                vk.DestroyImageView(device, new(item.Handle), null);
                break;
            case ResourceKind.Sampler:
                vk.DestroySampler(device, new(item.Handle), null);
                break;
            case ResourceKind.ShaderModule:
                vk.DestroyShaderModule(device, new(item.Handle), null);
                break;
            case ResourceKind.Pipeline:
                vk.DestroyPipeline(device, new(item.Handle), null);
                break;
            case ResourceKind.PipelineLayout:
                vk.DestroyPipelineLayout(device, new(item.Handle), null);
                break;
            case ResourceKind.DescriptorSetLayout:
                vk.DestroyDescriptorSetLayout(device, new(item.Handle), null);
                break;
            case ResourceKind.DescriptorPool:
                vk.DestroyDescriptorPool(device, new(item.Handle), null);
                break;
            case ResourceKind.CommandPool:
                vk.DestroyCommandPool(device, new(item.Handle), null);
                break;
            case ResourceKind.Fence:
                vk.DestroyFence(device, new(item.Handle), null);
                break;
            case ResourceKind.Semaphore:
                vk.DestroySemaphore(device, new(item.Handle), null);
                break;
            case ResourceKind.Swapchain:
                vk.DestroySwapchainKHR(device, new(item.Handle), null);
                break;
        }
    }

    private enum ResourceKind
    {
        Buffer,
        Image,
        ImageView,
        Sampler,
        ShaderModule,
        Pipeline,
        PipelineLayout,
        DescriptorSetLayout,
        DescriptorPool,
        CommandPool,
        Fence,
        Semaphore,
        Swapchain,
    }

    private readonly record struct QueuedHandle(ResourceKind Kind, ulong Handle);

    private class DeletionSlot
    {
        internal readonly List<QueuedHandle> Handles = [];
        internal readonly List<VulkanAllocation> Allocations = [];
    }
}
