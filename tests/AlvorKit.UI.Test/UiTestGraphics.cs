namespace AlvorKit;

/// <summary>Minimal fake <see cref="IGraphics2DBackend"/> so UI tests can run without a GPU or graphics API.</summary>
internal class UiTestGraphics : IGraphics2DBackend
{
    private int drawCount;

    internal int DrawCount => drawCount;

    public int MaxTextureSlots => 16;

    public ITextureBackend CreateTexture(Vec2u size) => new UiTestTexture(size);

    public void CopyTextureRegions(ITextureBackend source, ITextureBackend destination, ReadOnlySpan<TextureCopyRegion> regions) { }

    public void Flush(
        ReadOnlySpan<SpriteBatchVertex> vertices,
        ReadOnlySpan<SpriteBatchSection> sections,
        ReadOnlySpan<Texture> textures,
        Box2 viewport,
        Vec2 canvasSize) =>
        drawCount++;

    public void Dispose() { }

    private class UiTestTexture(Vec2u size) : ITextureBackend
    {
        public Vec2u Size => size;
        public TextureOrigin Origin => TextureOrigin.TopLeft;
        public void SetSampling(TextureFilter minFilter, TextureFilter magFilter, TextureWrap wrapS, TextureWrap wrapT) { }
        public void Upload(ReadOnlySpan<byte> rgbaBytes, bool generateMipmaps) { }
        public void UploadRegion(Vec2u origin, Vec2u regionSize, ReadOnlySpan<byte> rgbaBytes) { }
        public void Dispose() { }
    }
}
