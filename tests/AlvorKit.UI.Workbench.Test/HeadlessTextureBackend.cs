namespace AlvorKit;

/// <summary>Minimal no-GPU texture backend backing headless workbench UI runtime tests.</summary>
/// <param name="size">Texture dimensions in pixels.</param>
internal class HeadlessTextureBackend(Vec2u size) : ITextureBackend
{
    /// <inheritdoc />
    public Vec2u Size => size;

    /// <inheritdoc />
    public TextureOrigin Origin => TextureOrigin.TopLeft;

    /// <inheritdoc />
    public void SetSampling(TextureFilter minFilter, TextureFilter magFilter, TextureWrap wrapS, TextureWrap wrapT) { }

    /// <inheritdoc />
    public void Upload(ReadOnlySpan<byte> rgbaBytes, bool generateMipmaps) { }

    /// <inheritdoc />
    public void UploadRegion(Vec2u origin, Vec2u regionSize, ReadOnlySpan<byte> rgbaBytes) { }

    /// <inheritdoc />
    public void Dispose() { }
}
