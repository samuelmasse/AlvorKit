namespace AlvorKit;

/// <summary>Verifies VRAM slab sub-allocation, deferred frame-in-flight retirement, and hierarchical VkLayer disposal.</summary>
[TestClass]
public unsafe class VkLayerTest
{
    /// <summary>Sub-allocates aligned slices inside one slab, coalesces freed spans, and separates linear/optimal pools.</summary>
    [TestMethod]
    public void Allocator_SubAllocatesAlignsCoalescesAndSeparatesOptimalPools()
    {
        var vk = new RecordingVk();
        var props = MakeMemoryProperties();
        using var allocator = new VulkanMemoryAllocator(vk, new(1), props, slabSize: 4096);

        var a = allocator.Allocate(
            new() { Size = 300, Alignment = 256, MemoryTypeBits = 0b11 }, VulkanMemoryUsage.GpuOnly, isOptimalImage: false);
        var b = allocator.Allocate(
            new() { Size = 200, Alignment = 256, MemoryTypeBits = 0b11 }, VulkanMemoryUsage.GpuOnly, isOptimalImage: false);
        var img = allocator.Allocate(
            new() { Size = 512, Alignment = 256, MemoryTypeBits = 0b11 }, VulkanMemoryUsage.GpuOnly, isOptimalImage: true);

        Assert.AreEqual(0UL, a.Offset);
        Assert.AreEqual(512UL, b.Offset);
        Assert.AreEqual(a.Memory, b.Memory);
        Assert.AreNotEqual(a.Memory, img.Memory);
        Assert.AreEqual(2, allocator.LiveBlockCount);
        Assert.IsFalse(a.IsDedicated);

        allocator.Free(a);
        allocator.Free(b);

        var big = allocator.Allocate(
            new() { Size = 1024, Alignment = 256, MemoryTypeBits = 0b11 }, VulkanMemoryUsage.GpuOnly, isOptimalImage: false);
        Assert.AreEqual(0UL, big.Offset);
        Assert.AreEqual(a.Memory, big.Memory);
        Assert.AreEqual(2, allocator.LiveBlockCount);
    }

    /// <summary>Tracks reserved and sub-allocated device/host bytes across pooled slabs and dedicated blocks.</summary>
    [TestMethod]
    public void Allocator_GetStats_TracksSlabsDedicatedAndFrees()
    {
        var vk = new RecordingVk();
        using var allocator = new VulkanMemoryAllocator(vk, new(1), MakeMemoryProperties(), slabSize: 4096);

        var devSlice = allocator.Allocate(
            new() { Size = 512, Alignment = 256, MemoryTypeBits = 0b11 }, VulkanMemoryUsage.GpuOnly, isOptimalImage: false);
        var hostSlice = allocator.Allocate(
            new() { Size = 256, Alignment = 64, MemoryTypeBits = 0b11 }, VulkanMemoryUsage.CpuToGpu, isOptimalImage: false);
        var devDedicated = allocator.Allocate(
            new() { Size = 3000, Alignment = 256, MemoryTypeBits = 0b11 }, VulkanMemoryUsage.GpuOnly, isOptimalImage: true);
        var hostDedicated = allocator.Allocate(
            new() { Size = 2500, Alignment = 64, MemoryTypeBits = 0b11 }, VulkanMemoryUsage.GpuToCpu, isOptimalImage: false);

        Assert.IsTrue(devDedicated.IsDedicated);
        var stats = allocator.GetStats();
        Assert.AreEqual(4096UL + 3000UL, stats.DeviceAllocatedBytes);
        Assert.AreEqual(512UL + 3000UL, stats.DeviceUsedBytes);
        Assert.AreEqual(4096UL + 2500UL, stats.HostAllocatedBytes);
        Assert.AreEqual(256UL + 2500UL, stats.HostUsedBytes);
        Assert.AreEqual(2, stats.SlabCount);
        Assert.AreEqual(2, stats.DedicatedCount);

        allocator.Free(devSlice);
        allocator.Free(hostSlice);
        allocator.Free(devDedicated);
        allocator.Free(hostDedicated);

        var afterFree = allocator.GetStats();
        Assert.AreEqual(4096UL, afterFree.DeviceAllocatedBytes);
        Assert.AreEqual(0UL, afterFree.DeviceUsedBytes);
        Assert.AreEqual(4096UL, afterFree.HostAllocatedBytes);
        Assert.AreEqual(0UL, afterFree.HostUsedBytes);
        Assert.AreEqual(2, afterFree.SlabCount);
        Assert.AreEqual(0, afterFree.DedicatedCount);
    }

    /// <summary>Spills into a new slab when full, creates alignment padding spans, and validates allocator edge cases.</summary>
    [TestMethod]
    public void Allocator_SpillsSlabsHandlesPaddingAndValidatesInputs()
    {
        var vk = new RecordingVk { MemoryProperties = MakeMemoryProperties() };
        Assert.Throws<ArgumentOutOfRangeException>(() => new VulkanMemoryAllocator(vk, new(1), MakeMemoryProperties(), 0));

        using var queried = new VulkanMemoryAllocator(vk, new(1), new(1));
        var fallback = queried.Allocate(
            new() { Size = 64, Alignment = 16, MemoryTypeBits = 0b01 }, VulkanMemoryUsage.GpuToCpu, isOptimalImage: false);
        Assert.IsFalse(fallback.IsNull);
        Assert.Throws<InvalidOperationException>(() => queried.Allocate(
            new() { Size = 64, Alignment = 16, MemoryTypeBits = 0 }, VulkanMemoryUsage.GpuOnly, isOptimalImage: false));
        Assert.Throws<ArgumentOutOfRangeException>(() => queried.Allocate(
            new() { Size = 64, Alignment = 16, MemoryTypeBits = 0b11 }, (VulkanMemoryUsage)99, isOptimalImage: false));

        using var small = new VulkanMemoryAllocator(vk, new(1), MakeMemoryProperties(), slabSize: 512);
        var unaligned = small.Allocate(
            new() { Size = 16, Alignment = 16, MemoryTypeBits = 0b11 }, VulkanMemoryUsage.GpuOnly, isOptimalImage: false);
        var padded = small.Allocate(
            new() { Size = 128, Alignment = 128, MemoryTypeBits = 0b11 }, VulkanMemoryUsage.GpuOnly, isOptimalImage: false);
        var third = small.Allocate(
            new() { Size = 128, Alignment = 128, MemoryTypeBits = 0b11 }, VulkanMemoryUsage.GpuOnly, isOptimalImage: false);
        var spill = small.Allocate(
            new() { Size = 256, Alignment = 128, MemoryTypeBits = 0b11 }, VulkanMemoryUsage.GpuOnly, isOptimalImage: false);

        Assert.AreEqual(128UL, padded.Offset);
        Assert.AreNotEqual(unaligned.Memory, spill.Memory);
        Assert.AreEqual(2, small.LiveBlockCount);

        small.Free(third);
        small.Free(padded);
        small.Free(unaligned);
        small.Free(default);
        small.Free(new(new(99), 0, 16, 0, BlockId: 999, IsDedicated: false));
        small.Dispose();
        small.Dispose();
    }

    /// <summary>Disposing a parent layer retires child resources before parent resources and waits until the frame slot recycles.</summary>
    [TestMethod]
    public void VkLayer_HierarchicalDisposalDefersDestructionUntilFrameSlotRecycles()
    {
        var vk = new RecordingVk();
        var device = new VkDevice(1);
        using var allocator = new VulkanMemoryAllocator(vk, device, MakeMemoryProperties(), slabSize: 65536);
        var deletions = new VulkanDeferredDeletionQueue(vk, device, allocator, framesInFlight: 2);
        var root = new VkLayer(vk, new(7), device, allocator, deletions);
        var child = new VkLayer(root);

        Assert.AreEqual(new VkPhysicalDevice(7), root.PhysicalDevice);
        var rootBuf = root.CreateBuffer(256, VkBufferUsageFlags.VertexBuffer, VulkanMemoryUsage.CpuToGpu);
        var childBuf = child.CreateBuffer(512, VkBufferUsageFlags.IndexBuffer, VulkanMemoryUsage.GpuOnly);
        Assert.AreNotEqual(0, rootBuf.MappedPointer);
        Assert.AreEqual(0, childBuf.MappedPointer);

        deletions.BeginFrameSlot(0);
        Assert.AreEqual(0, deletions.CurrentSlot);
        child.Dispose();
        child.Dispose();

        // Still in flight during frame 0 and frame 1!
        Assert.AreEqual(0, vk.DestroyedBuffers.Count);

        deletions.BeginFrameSlot(1);
        Assert.AreEqual(1, deletions.CurrentSlot);
        Assert.AreEqual(0, vk.DestroyedBuffers.Count);

        // Slot 0 recycled -> child buffer destroyed now!
        deletions.BeginFrameSlot(0);
        CollectionAssert.AreEqual(new[] { childBuf.Buffer.Handle }, vk.DestroyedBuffers);

        root.Dispose();
        deletions.DrainAll();
        CollectionAssert.AreEqual(new[] { childBuf.Buffer.Handle, rootBuf.Buffer.Handle }, vk.DestroyedBuffers);
    }

    /// <summary>Reports live device and host buffer/image bytes per layer and across children, updating on retire and dispose.</summary>
    [TestMethod]
    public void VkLayer_GetMemoryUsage_TracksBuffersImagesChildrenAndRetirement()
    {
        var vk = new RecordingVk();
        var device = new VkDevice(1);
        using var allocator = new VulkanMemoryAllocator(vk, device, MakeMemoryProperties(), slabSize: 65536);
        var deletions = new VulkanDeferredDeletionQueue(vk, device, allocator, framesInFlight: 2);
        using var root = new VkLayer(vk, new(1), device, allocator, deletions);
        var child = new VkLayer(root);

        var imageInfo = new VkImageCreateInfo { Tiling = VkImageTiling.Optimal, Format = VkFormat.R8g8b8a8Unorm };
        var rootHostBuf = root.CreateBuffer(256, VkBufferUsageFlags.UniformBuffer, VulkanMemoryUsage.CpuToGpu);
        var rootDevImg = root.CreateImage(imageInfo, VulkanMemoryUsage.GpuOnly);
        var childDevBuf = child.CreateBuffer(512, VkBufferUsageFlags.VertexBuffer, VulkanMemoryUsage.GpuOnly);
        var childHostImg = child.CreateImage(imageInfo, VulkanMemoryUsage.GpuToCpu);

        var rootOnly = root.GetMemoryUsage();
        Assert.AreEqual(0UL, rootOnly.DeviceBufferBytes);
        Assert.AreEqual(1024UL, rootOnly.DeviceImageBytes);
        Assert.AreEqual(256UL, rootOnly.HostBufferBytes);
        Assert.AreEqual(0UL, rootOnly.HostImageBytes);
        Assert.AreEqual(1, rootOnly.BufferCount);
        Assert.AreEqual(1, rootOnly.ImageCount);
        Assert.AreEqual(1024UL, rootOnly.DeviceBytes);
        Assert.AreEqual(256UL, rootOnly.HostBytes);
        Assert.AreEqual(1280UL, rootOnly.TotalBytes);

        var rootWithChildren = root.GetMemoryUsage(true);
        Assert.AreEqual(512UL, rootWithChildren.DeviceBufferBytes);
        Assert.AreEqual(1024UL, rootWithChildren.DeviceImageBytes);
        Assert.AreEqual(256UL, rootWithChildren.HostBufferBytes);
        Assert.AreEqual(1024UL, rootWithChildren.HostImageBytes);
        Assert.AreEqual(2, rootWithChildren.BufferCount);
        Assert.AreEqual(2, rootWithChildren.ImageCount);
        Assert.AreEqual(1536UL, rootWithChildren.DeviceBytes);
        Assert.AreEqual(1280UL, rootWithChildren.HostBytes);
        Assert.AreEqual(2816UL, rootWithChildren.TotalBytes);

        child.Retire(childDevBuf);
        root.Retire(rootHostBuf);
        root.Retire(rootDevImg);
        var afterRetire = root.GetMemoryUsage(true);
        Assert.AreEqual(0UL, afterRetire.DeviceBytes);
        Assert.AreEqual(1024UL, afterRetire.HostImageBytes);
        Assert.AreEqual(0, afterRetire.BufferCount);
        Assert.AreEqual(1, afterRetire.ImageCount);

        child.Dispose();
        var afterChildDispose = root.GetMemoryUsage(true);
        Assert.AreEqual(0UL, afterChildDispose.TotalBytes);
        Assert.AreEqual(0, afterChildDispose.ImageCount);
        Assert.IsFalse(childHostImg.IsNull);
        deletions.DrainAll();
    }

    /// <summary>Creates, retires, and drains all Vulkan object kinds in safe deferred order.</summary>
    [TestMethod]
    public void VkLayer_CreatesRetiresAndDestroysAllVulkanObjectKinds()
    {
        var vk = new RecordingVk();
        var device = new VkDevice(1);
        using var allocator = new VulkanMemoryAllocator(vk, device, MakeMemoryProperties(), slabSize: 65536);
        Assert.Throws<ArgumentOutOfRangeException>(() => new VulkanDeferredDeletionQueue(vk, device, allocator, 0));

        var deletions = new VulkanDeferredDeletionQueue(vk, device, allocator, framesInFlight: 2);
        using (var layer = new VkLayer(vk, new(1), device, allocator, deletions))
        {
            var view1 = layer.CreateImageView(default);
            var view2 = layer.CreateImageView(default);
            var sampler1 = layer.CreateSampler(default);
            var sampler2 = layer.CreateSampler(default);
            var shader1 = layer.CreateShaderModule([1, 2, 3, 4]);
            var shader2 = layer.CreateShaderModule([5, 6, 7, 8]);
            var dsLayout = layer.CreateDescriptorSetLayout(default);
            var dsPool = layer.CreateDescriptorPool(default);
            var pipeLayout = layer.CreatePipelineLayout(default);
            var pipe1 = layer.CreateGraphicsPipeline(default);
            var pipe2 = layer.CreateGraphicsPipeline(default);
            var cmdPool = layer.CreateCommandPool(0, VkCommandPoolCreateFlags.ResetCommandBuffer);
            var fence1 = layer.CreateFence(true);
            var fence2 = layer.CreateFence(false);
            var sem = layer.CreateSemaphore();

            layer.Retire(view1);
            layer.Retire(view1);
            layer.Retire(sampler1);
            layer.Retire(sampler1);
            layer.Retire(shader1);
            layer.Retire(shader1);
            layer.Retire(pipe1);
            layer.Retire(pipe1);
            layer.Retire(default(VulkanBuffer));
            layer.Retire(default(VulkanImage));

            Assert.AreNotEqual(0UL, view2.Handle);
            Assert.AreNotEqual(0UL, sampler2.Handle);
            Assert.AreNotEqual(0UL, shader2.Handle);
            Assert.AreNotEqual(0UL, dsLayout.Handle);
            Assert.AreNotEqual(0UL, dsPool.Handle);
            Assert.AreNotEqual(0UL, pipeLayout.Handle);
            Assert.AreNotEqual(0UL, pipe2.Handle);
            Assert.AreNotEqual(0UL, cmdPool.Handle);
            Assert.AreNotEqual(0UL, fence1.Handle);
            Assert.AreNotEqual(0UL, fence2.Handle);
            Assert.AreNotEqual(0UL, sem.Handle);
        }

        var rawAlloc = allocator.Allocate(
            new() { Size = 256, Alignment = 256, MemoryTypeBits = 0b11 }, VulkanMemoryUsage.GpuOnly, isOptimalImage: false);
        deletions.Enqueue(rawAlloc);
        deletions.Enqueue(default(VulkanAllocation));
        deletions.Enqueue(default(VulkanBuffer));
        deletions.Enqueue(default(VulkanImage));
        deletions.Enqueue(default(VkSwapchainKHR));
        deletions.Enqueue(new VkSwapchainKHR(42));
        deletions.DrainAll();

        Assert.AreEqual(16, vk.DestroyedOtherHandles.Count);
        Assert.AreEqual(0UL, allocator.GetStats().DeviceUsedBytes);
    }

    /// <summary>Cleans up native handles and allocations when binding fails and rejects invalid SPIR-V lengths.</summary>
    [TestMethod]
    public void VkLayer_BindFailureAndInvalidSpirv_CleanUpAndThrow()
    {
        var vk = new RecordingVk { FailBind = true };
        var device = new VkDevice(1);
        using var allocator = new VulkanMemoryAllocator(vk, device, MakeMemoryProperties(), slabSize: 65536);
        var deletions = new VulkanDeferredDeletionQueue(vk, device, allocator, framesInFlight: 2);
        using var layer = new VkLayer(vk, new(1), device, allocator, deletions);

        var bufEx = Assert.Throws<VulkanException>(() =>
            layer.CreateBuffer(256, VkBufferUsageFlags.VertexBuffer, VulkanMemoryUsage.GpuOnly));
        Assert.AreEqual(VkResult.ErrorOutOfDeviceMemory, bufEx.Result);
        Assert.AreEqual(1, vk.DestroyedBuffers.Count);

        var imgEx = Assert.Throws<VulkanException>(() =>
            layer.CreateImage(new() { Tiling = VkImageTiling.Optimal }, VulkanMemoryUsage.GpuOnly));
        Assert.AreEqual(VkResult.ErrorOutOfDeviceMemory, imgEx.Result);
        Assert.AreEqual(1, vk.DestroyedOtherHandles.Count);
        Assert.AreEqual(0UL, allocator.GetStats().DeviceUsedBytes);

        Assert.Throws<ArgumentException>(() => layer.CreateShaderModule([]));
        Assert.Throws<ArgumentException>(() => layer.CreateShaderModule([1, 2, 3]));
    }

    /// <summary>Reports parent linkage and live direct resource counts across Vulkan object categories.</summary>
    [TestMethod]
    public void VkLayer_ReportsParentAndLiveResourceCounts()
    {
        var vk = new RecordingVk();
        var device = new VkDevice(1);
        using var allocator = new VulkanMemoryAllocator(vk, device, MakeMemoryProperties(), slabSize: 65536);
        var deletions = new VulkanDeferredDeletionQueue(vk, device, allocator, framesInFlight: 2);
        using var parent = new VkLayer(vk, new(1), device, allocator, deletions);
        using var child = new VkLayer(parent);

        Assert.IsNull(parent.Parent);
        Assert.AreSame(parent, child.Parent);

        var buf = child.CreateBuffer(256, VkBufferUsageFlags.VertexBuffer, VulkanMemoryUsage.GpuOnly);
        child.CreateImage(new() { Tiling = VkImageTiling.Optimal }, VulkanMemoryUsage.GpuOnly);
        child.CreateSampler(new());
        child.CreateShaderModule([1, 2, 3, 4]);
        child.CreateFence(false);
        child.CreateSemaphore();

        var counts = child.GetResourceCounts();
        Assert.AreEqual(1, counts.Buffers);
        Assert.AreEqual(1, counts.Images);
        Assert.AreEqual(1, counts.Samplers);
        Assert.AreEqual(1, counts.ShaderModules);
        Assert.AreEqual(1, counts.Fences);
        Assert.AreEqual(1, counts.Semaphores);
        Assert.AreEqual(6, counts.Total);

        child.Retire(buf);
        Assert.AreEqual(0, child.GetResourceCounts().Buffers);
        Assert.AreEqual(5, child.GetResourceCounts().Total);
    }

    private static VkPhysicalDeviceMemoryProperties MakeMemoryProperties()
    {
        VkPhysicalDeviceMemoryProperties props = default;
        props.MemoryTypeCount = 2;
        props.MemoryTypes[0] = new() { PropertyFlags = VkMemoryPropertyFlags.DeviceLocal, HeapIndex = 0 };
        props.MemoryTypes[1] = new()
        {
            PropertyFlags = VkMemoryPropertyFlags.HostVisible | VkMemoryPropertyFlags.HostCoherent,
            HeapIndex = 1,
        };
        return props;
    }

    private class RecordingVk : VkNoop
    {
        private readonly Dictionary<ulong, ulong> bufferSizes = [];
        internal readonly List<ulong> DestroyedBuffers = [];
        internal readonly List<ulong> DestroyedOtherHandles = [];
        private ulong nextHandle = 1;
        internal VkPhysicalDeviceMemoryProperties MemoryProperties;
        internal bool FailBind;

        public override void GetPhysicalDeviceMemoryProperties(
            VkPhysicalDevice physicalDevice, VkPhysicalDeviceMemoryProperties* pMemoryProperties) =>
            *pMemoryProperties = MemoryProperties;

        public override VkResult CreateBuffer(
            VkDevice device, VkBufferCreateInfo* pCreateInfo, VkAllocationCallbacks* pAllocator, VkBuffer* pBuffer)
        {
            var handle = nextHandle++;
            bufferSizes[handle] = pCreateInfo->Size;
            *pBuffer = new(handle);
            return VkResult.Success;
        }

        public override void GetBufferMemoryRequirements(
            VkDevice device, VkBuffer buffer, VkMemoryRequirements* pMemoryRequirements)
        {
            var size = bufferSizes.TryGetValue(buffer.Handle, out var requested) ? requested : 256UL;
            *pMemoryRequirements = new() { Size = size, Alignment = 256, MemoryTypeBits = 0b11 };
        }

        public override VkResult BindBufferMemory(VkDevice device, VkBuffer buffer, VkDeviceMemory memory, ulong memoryOffset) =>
            FailBind ? VkResult.ErrorOutOfDeviceMemory : VkResult.Success;

        public override VkResult CreateImage(
            VkDevice device, VkImageCreateInfo* pCreateInfo, VkAllocationCallbacks* pAllocator, VkImage* pImage)
        {
            *pImage = new(nextHandle++);
            return VkResult.Success;
        }

        public override void GetImageMemoryRequirements(
            VkDevice device, VkImage image, VkMemoryRequirements* pMemoryRequirements) =>
            *pMemoryRequirements = new() { Size = 1024, Alignment = 256, MemoryTypeBits = 0b11 };

        public override VkResult BindImageMemory(VkDevice device, VkImage image, VkDeviceMemory memory, ulong memoryOffset) =>
            FailBind ? VkResult.ErrorOutOfDeviceMemory : VkResult.Success;

        public override VkResult CreateImageView(
            VkDevice device, VkImageViewCreateInfo* pCreateInfo, VkAllocationCallbacks* pAllocator, VkImageView* pView)
        {
            *pView = new(nextHandle++);
            return VkResult.Success;
        }

        public override VkResult CreateSampler(
            VkDevice device, VkSamplerCreateInfo* pCreateInfo, VkAllocationCallbacks* pAllocator, VkSampler* pSampler)
        {
            *pSampler = new(nextHandle++);
            return VkResult.Success;
        }

        public override VkResult CreateShaderModule(
            VkDevice device, VkShaderModuleCreateInfo* pCreateInfo, VkAllocationCallbacks* pAllocator, VkShaderModule* pShaderModule)
        {
            *pShaderModule = new(nextHandle++);
            return VkResult.Success;
        }

        public override VkResult CreateDescriptorSetLayout(
            VkDevice device,
            VkDescriptorSetLayoutCreateInfo* pCreateInfo,
            VkAllocationCallbacks* pAllocator,
            VkDescriptorSetLayout* pSetLayout)
        {
            *pSetLayout = new(nextHandle++);
            return VkResult.Success;
        }

        public override VkResult CreateDescriptorPool(
            VkDevice device, VkDescriptorPoolCreateInfo* pCreateInfo, VkAllocationCallbacks* pAllocator, VkDescriptorPool* pDescriptorPool)
        {
            *pDescriptorPool = new(nextHandle++);
            return VkResult.Success;
        }

        public override VkResult CreatePipelineLayout(
            VkDevice device, VkPipelineLayoutCreateInfo* pCreateInfo, VkAllocationCallbacks* pAllocator, VkPipelineLayout* pPipelineLayout)
        {
            *pPipelineLayout = new(nextHandle++);
            return VkResult.Success;
        }

        public override VkResult CreateGraphicsPipelines(
            VkDevice device,
            VkPipelineCache pipelineCache,
            uint createInfoCount,
            VkGraphicsPipelineCreateInfo* pCreateInfos,
            VkAllocationCallbacks* pAllocator,
            VkPipeline* pPipelines)
        {
            *pPipelines = new(nextHandle++);
            return VkResult.Success;
        }

        public override VkResult CreateCommandPool(
            VkDevice device, VkCommandPoolCreateInfo* pCreateInfo, VkAllocationCallbacks* pAllocator, VkCommandPool* pCommandPool)
        {
            *pCommandPool = new(nextHandle++);
            return VkResult.Success;
        }

        public override VkResult CreateFence(
            VkDevice device, VkFenceCreateInfo* pCreateInfo, VkAllocationCallbacks* pAllocator, VkFence* pFence)
        {
            *pFence = new(nextHandle++);
            return VkResult.Success;
        }

        public override VkResult CreateSemaphore(
            VkDevice device, VkSemaphoreCreateInfo* pCreateInfo, VkAllocationCallbacks* pAllocator, VkSemaphore* pSemaphore)
        {
            *pSemaphore = new(nextHandle++);
            return VkResult.Success;
        }

        public override VkResult AllocateMemory(
            VkDevice device, VkMemoryAllocateInfo* pAllocateInfo, VkAllocationCallbacks* pAllocator, VkDeviceMemory* pMemory)
        {
            *pMemory = new(nextHandle++);
            return VkResult.Success;
        }

        public override VkResult MapMemory(
            VkDevice device, VkDeviceMemory memory, ulong offset, ulong size, VkMemoryMapFlags flags, void** ppData)
        {
            *ppData = (void*)0x10000;
            return VkResult.Success;
        }

        public override void DestroyBuffer(VkDevice device, VkBuffer buffer, VkAllocationCallbacks* pAllocator) =>
            DestroyedBuffers.Add(buffer.Handle);

        public override void DestroyImage(VkDevice device, VkImage image, VkAllocationCallbacks* pAllocator) =>
            DestroyedOtherHandles.Add(image.Handle);

        public override void DestroyImageView(VkDevice device, VkImageView imageView, VkAllocationCallbacks* pAllocator) =>
            DestroyedOtherHandles.Add(imageView.Handle);

        public override void DestroySampler(VkDevice device, VkSampler sampler, VkAllocationCallbacks* pAllocator) =>
            DestroyedOtherHandles.Add(sampler.Handle);

        public override void DestroyShaderModule(VkDevice device, VkShaderModule shaderModule, VkAllocationCallbacks* pAllocator) =>
            DestroyedOtherHandles.Add(shaderModule.Handle);

        public override void DestroyPipeline(VkDevice device, VkPipeline pipeline, VkAllocationCallbacks* pAllocator) =>
            DestroyedOtherHandles.Add(pipeline.Handle);

        public override void DestroyPipelineLayout(VkDevice device, VkPipelineLayout pipelineLayout, VkAllocationCallbacks* pAllocator) =>
            DestroyedOtherHandles.Add(pipelineLayout.Handle);

        public override void DestroyDescriptorSetLayout(
            VkDevice device, VkDescriptorSetLayout descriptorSetLayout, VkAllocationCallbacks* pAllocator) =>
            DestroyedOtherHandles.Add(descriptorSetLayout.Handle);

        public override void DestroyDescriptorPool(VkDevice device, VkDescriptorPool descriptorPool, VkAllocationCallbacks* pAllocator) =>
            DestroyedOtherHandles.Add(descriptorPool.Handle);

        public override void DestroyCommandPool(VkDevice device, VkCommandPool commandPool, VkAllocationCallbacks* pAllocator) =>
            DestroyedOtherHandles.Add(commandPool.Handle);

        public override void DestroyFence(VkDevice device, VkFence fence, VkAllocationCallbacks* pAllocator) =>
            DestroyedOtherHandles.Add(fence.Handle);

        public override void DestroySemaphore(VkDevice device, VkSemaphore semaphore, VkAllocationCallbacks* pAllocator) =>
            DestroyedOtherHandles.Add(semaphore.Handle);

        public override void DestroySwapchainKHR(VkDevice device, VkSwapchainKHR swapchain, VkAllocationCallbacks* pAllocator) =>
            DestroyedOtherHandles.Add(swapchain.Handle);
    }
}
