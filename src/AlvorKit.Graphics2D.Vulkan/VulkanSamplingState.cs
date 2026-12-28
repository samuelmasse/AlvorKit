namespace AlvorKit;

/// <summary>Value key capturing Vulkan sampler filter, wrap, and mip-level state.</summary>
internal readonly record struct VulkanSamplingState(
    TextureFilter MinFilter,
    TextureFilter MagFilter,
    TextureWrap WrapS,
    TextureWrap WrapT,
    uint MipLevels);
