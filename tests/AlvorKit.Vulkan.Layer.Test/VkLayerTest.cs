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

        var a = allocator.Allocate(new() { Size = 300, Alignment = 256, MemoryTypeBits = 0b11 }, VulkanMemoryUsage.GpuOnly, isOptimalImage: false);
        var b = allocator.Allocate(new() { Size = 200, Alignment = 256, MemoryTypeBits = 0b11 }, VulkanMemoryUsage.GpuOnly, isOptimalImage: false);
        var img = allocator.Allocate(new() { Size = 512, Alignment = 256, MemoryTypeBits = 0b11 }, VulkanMemoryUsage.GpuOnly, isOptimalImage: true);

        Assert.AreEqual(0UL, a.Offset);
        Assert.AreEqual(512UL, b.Offset);
        Assert.AreEqual(a.Memory, b.Memory);
        Assert.AreNotEqual(a.Memory, img.Memory);
        Assert.AreEqual(2, allocator.LiveBlockCount);

        allocator.Free(a);
        allocator.Free(b);

        var big = allocator.Allocate(new() { Size = 1024, Alignment = 256, MemoryTypeBits = 0b11 }, VulkanMemoryUsage.GpuOnly, isOptimalImage: false);
        Assert.AreEqual(0UL, big.Offset);
        Assert.AreEqual(a.Memory, big.Memory);
        Assert.AreEqual(2, allocator.LiveBlockCount);
    }

    /// <summary>Disposing a parent layer retires child resources before parent resources and waits until the frame slot recycles.</summary>
    [TestMethod]
    public void VkLayer_HierarchicalDisposalDefersDestructionUntilFrameSlotRecycles()
    {
        var vk = new RecordingVk();
        var device = new VkDevice(1);
        using var allocator = new VulkanMemoryAllocator(vk, device, MakeMemoryProperties(), slabSize: 65536);
        var deletions = new VulkanDeferredDeletionQueue(vk, device, allocator, framesInFlight: 2);
        var root = new VkLayer(vk, new(1), device, allocator, deletions);
        var child = new VkLayer(root);

        var rootBuf = root.CreateBuffer(256, VkBufferUsageFlags.VertexBuffer, VulkanMemoryUsage.CpuToGpu);
        var childBuf = child.CreateBuffer(512, VkBufferUsageFlags.IndexBuffer, VulkanMemoryUsage.GpuOnly);

        deletions.BeginFrameSlot(0);
        child.Dispose();

        // Still in flight during frame 0 and frame 1!
        Assert.AreEqual(0, vk.DestroyedBuffers.Count);

        deletions.BeginFrameSlot(1);
        Assert.AreEqual(0, vk.DestroyedBuffers.Count);

        // Slot 0 recycled -> child buffer destroyed now!
        deletions.BeginFrameSlot(0);
        CollectionAssert.AreEqual(new[] { childBuf.Buffer.Handle }, vk.DestroyedBuffers);

        root.Dispose();
        deletions.DrainAll();
        CollectionAssert.AreEqual(new[] { childBuf.Buffer.Handle, rootBuf.Buffer.Handle }, vk.DestroyedBuffers);
    }

    private static VkPhysicalDeviceMemoryProperties MakeMemoryProperties()
    {
        VkPhysicalDeviceMemoryProperties props = default;
        props.MemoryTypeCount = 2;
        props.MemoryTypes[0] = new() { PropertyFlags = VkMemoryPropertyFlags.DeviceLocal, HeapIndex = 0 };
        props.MemoryTypes[1] = new() { PropertyFlags = VkMemoryPropertyFlags.HostVisible | VkMemoryPropertyFlags.HostCoherent, HeapIndex = 1 };
        return props;
    }

    private class RecordingVk : VkNoop
    {
        private ulong nextHandle = 1;
        internal readonly List<ulong> DestroyedBuffers = [];

        public override VkResult CreateBuffer(VkDevice device, VkBufferCreateInfo* pCreateInfo, VkAllocationCallbacks* pAllocator, VkBuffer* pBuffer)
        {
            *pBuffer = new(nextHandle++);
            return VkResult.Success;
        }

        public override void GetBufferMemoryRequirements(VkDevice device, VkBuffer buffer, VkMemoryRequirements* pMemoryRequirements)
        {
            *pMemoryRequirements = new() { Size = 256, Alignment = 256, MemoryTypeBits = 0b11 };
        }

        public override VkResult AllocateMemory(VkDevice device, VkMemoryAllocateInfo* pAllocateInfo, VkAllocationCallbacks* pAllocator, VkDeviceMemory* pMemory)
        {
            *pMemory = new(nextHandle++);
            return VkResult.Success;
        }

        public override VkResult MapMemory(VkDevice device, VkDeviceMemory memory, ulong offset, ulong size, VkMemoryMapFlags flags, void** ppData)
        {
            *ppData = (void*)0x10000;
            return VkResult.Success;
        }

        public override void DestroyBuffer(VkDevice device, VkBuffer buffer, VkAllocationCallbacks* pAllocator) =>
            DestroyedBuffers.Add(buffer.Handle);
    }
}
