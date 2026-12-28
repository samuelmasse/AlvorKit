namespace AlvorKit;

/// <summary>Creates Vulkan samplers matching <see cref="VulkanSamplingState"/> settings.</summary>
internal static class VulkanTextureSampler
{
    /// <summary>Creates a <see cref="VkSampler"/> owned by <paramref name="layer"/> for <paramref name="state"/>.</summary>
    internal static VkSampler Create(VkLayer layer, VulkanSamplingState state)
    {
        var info = new VkSamplerCreateInfo
        {
            MinFilter = ToVkFilter(state.MinFilter),
            MagFilter = ToVkFilter(state.MagFilter),
            MipmapMode = ToVkMipmapMode(state.MinFilter),
            AddressModeU = ToVkAddressMode(state.WrapS),
            AddressModeV = ToVkAddressMode(state.WrapT),
            AddressModeW = VkSamplerAddressMode.ClampToEdge,
            MinLod = 0f,
            MaxLod = state.MipLevels > 1 ? state.MipLevels : 0f,
            BorderColor = VkBorderColor.FloatTransparentBlack,
        };
        return layer.CreateSampler(in info);
    }

    private static VkFilter ToVkFilter(TextureFilter filter) => filter switch
    {
        TextureFilter.Nearest or TextureFilter.NearestMipmapNearest or TextureFilter.NearestMipmapLinear => VkFilter.Nearest,
        _ => VkFilter.Linear,
    };

    private static VkSamplerMipmapMode ToVkMipmapMode(TextureFilter filter) => filter switch
    {
        TextureFilter.Nearest or TextureFilter.NearestMipmapNearest or TextureFilter.LinearMipmapNearest => VkSamplerMipmapMode.Nearest,
        _ => VkSamplerMipmapMode.Linear,
    };

    private static VkSamplerAddressMode ToVkAddressMode(TextureWrap wrap) => wrap switch
    {
        TextureWrap.ClampToEdge => VkSamplerAddressMode.ClampToEdge,
        TextureWrap.Repeat => VkSamplerAddressMode.Repeat,
        TextureWrap.MirroredRepeat => VkSamplerAddressMode.MirroredRepeat,
        _ => VkSamplerAddressMode.ClampToEdge,
    };
}
