namespace AlvorKit;

/// <summary>
/// Live Vulkan GPU memory bytes owned by one <see cref="VkLayer"/> (and optionally its child scopes).
/// </summary>
/// <param name="DeviceBufferBytes">Bytes of live device-only (<c>GpuOnly</c>) buffers owned by the layer.</param>
/// <param name="DeviceImageBytes">Bytes of live device-only (<c>GpuOnly</c>) images and textures owned by the layer.</param>
/// <param name="HostBufferBytes">Bytes of live host-visible mapped GPU buffers owned by the layer.</param>
/// <param name="HostImageBytes">Bytes of live host-visible images owned by the layer.</param>
/// <param name="BufferCount">Number of live tracked Vulkan buffers.</param>
/// <param name="ImageCount">Number of live tracked Vulkan images.</param>
public readonly record struct VulkanLayerMemoryUsage(
    ulong DeviceBufferBytes,
    ulong DeviceImageBytes,
    ulong HostBufferBytes,
    ulong HostImageBytes,
    int BufferCount,
    int ImageCount)
{
    /// <summary>Total device-only VRAM bytes owned by this layer.</summary>
    public ulong DeviceBytes => DeviceBufferBytes + DeviceImageBytes;
    /// <summary>Total host-visible mapped GPU bytes owned by this layer.</summary>
    public ulong HostBytes => HostBufferBytes + HostImageBytes;
    /// <summary>Total GPU bytes (device-only plus host-visible) owned by this layer.</summary>
    public ulong TotalBytes => DeviceBytes + HostBytes;
}
