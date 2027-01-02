namespace AlvorKit;

/// <summary>Minimal no-GPU 2D graphics backend allowing headless <see cref="UiRuntime"/> execution in unit tests.</summary>
internal class HeadlessGraphicsBackend : IGraphics2DBackend
{
    /// <inheritdoc />
    public int MaxTextureSlots => 16;

    /// <inheritdoc />
    public ITextureBackend CreateTexture(Vec2u size) => new HeadlessTextureBackend(size);

    /// <inheritdoc />
    public void CopyTextureRegions(ITextureBackend source, ITextureBackend destination, ReadOnlySpan<TextureCopyRegion> regions) { }

    /// <inheritdoc />
    public void Flush(
        ReadOnlySpan<SpriteBatchVertex> vertices,
        ReadOnlySpan<SpriteBatchSection> sections,
        ReadOnlySpan<Texture> textures,
        Box2 viewport,
        Vec2 canvasSize) { }

    /// <inheritdoc />
    public void Dispose() { }
}
