namespace AlvorKit;

/// <summary>
/// Non-owning <see cref="IVulkanSampledTexture"/> wrapping a caller-owned <see cref="VkImageView"/>
/// (expected in <see cref="VkImageLayout.ShaderReadOnlyOptimal"/> at draw time) with a <see cref="VkLayer"/>-owned sampler.
/// </summary>
public class VulkanSampledTextureView : IVulkanSampledTexture
{
    private readonly VkLayer layer;
    private readonly VkImageView imageView;
    private readonly Vec2u size;
    private VkSampler sampler;
    private VulkanSamplingState sampling;
    private bool disposed;

    /// <inheritdoc />
    public VkImageView ImageView => imageView;

    /// <inheritdoc />
    public VkSampler Sampler => sampler;

    /// <inheritdoc />
    public Vec2u Size => size;

    /// <inheritdoc />
    public TextureOrigin Origin => TextureOrigin.TopLeft;

    /// <summary>Wraps a single-mip caller-owned <paramref name="imageView"/> for 2D sampling.</summary>
    public VulkanSampledTextureView(VkLayer layer, VkImageView imageView, Vec2u size)
        : this(layer, imageView, size, 1u) { }

    /// <summary>Wraps a caller-owned <paramref name="imageView"/> with explicit <paramref name="mipLevels"/> for 2D sampling.</summary>
    public VulkanSampledTextureView(VkLayer layer, VkImageView imageView, Vec2u size, uint mipLevels)
    {
        if (mipLevels == 0)
            throw new ArgumentOutOfRangeException(nameof(mipLevels), "Mip level count must be at least 1.");

        this.layer = layer;
        this.imageView = imageView;
        this.size = size;
        sampling = new(TextureFilter.Linear, TextureFilter.Linear, TextureWrap.ClampToEdge, TextureWrap.ClampToEdge, mipLevels);
        sampler = VulkanTextureSampler.Create(layer, sampling);
    }

    /// <inheritdoc />
    public void SetSampling(TextureFilter minFilter, TextureFilter magFilter, TextureWrap wrapS, TextureWrap wrapT)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        var next = new VulkanSamplingState(minFilter, magFilter, wrapS, wrapT, sampling.MipLevels);

        if (next == sampling)
            return;

        sampling = next;
        layer.Retire(sampler);
        sampler = VulkanTextureSampler.Create(layer, sampling);
    }

    /// <inheritdoc />
    public void Upload(ReadOnlySpan<byte> rgbaBytes, bool generateMipmaps) =>
        throw new NotSupportedException("VulkanSampledTextureView wraps an external VkImageView and does not support pixel uploads.");

    /// <inheritdoc />
    public void UploadRegion(Vec2u origin, Vec2u regionSize, ReadOnlySpan<byte> rgbaBytes) =>
        throw new NotSupportedException("VulkanSampledTextureView wraps an external VkImageView and does not support pixel uploads.");

    /// <summary>Retires only the owned Vulkan sampler; the caller-owned image and image view are untouched.</summary>
    public void Dispose()
    {
        if (disposed)
            return;

        disposed = true;
        layer.Retire(sampler);
    }
}
