namespace AlvorKit;

/// <summary>API-agnostic recording <see cref="IGraphics2DBackend"/> used in font unit tests.</summary>
internal class FontsTestGraphics : IGraphics2DBackend
{
    private readonly List<FontsTestTexture> created = [];
    private readonly List<FontsTestTexture> disposed = [];
    private int copyRegionCalls;
    private int flushCalls;
    private SpriteBatchVertex[] lastVertices = [];
    private int uploadRegionCalls;
    private (Vec2u Origin, Vec2u Size) lastUploadRegion;
    private byte[] lastUploadRegionBytes = [];

    public int MaxTextureSlots => 16;
    public IReadOnlyList<FontsTestTexture> Created => created;
    public IReadOnlyList<FontsTestTexture> Disposed => disposed;
    public int CopyRegionCalls => copyRegionCalls;
    public int FlushCalls => flushCalls;
    public SpriteBatchVertex[] LastVertices => lastVertices;
    public int UploadRegionCalls => uploadRegionCalls;
    public (Vec2u Origin, Vec2u Size) LastUploadRegion => lastUploadRegion;
    public byte[] LastUploadRegionBytes => lastUploadRegionBytes;

    public ITextureBackend CreateTexture(Vec2u size)
    {
        var texture = new FontsTestTexture(this, size);
        created.Add(texture);
        return texture;
    }

    public void CopyTextureRegions(ITextureBackend source, ITextureBackend destination, ReadOnlySpan<TextureCopyRegion> regions) =>
        copyRegionCalls++;

    public void Flush(
        ReadOnlySpan<SpriteBatchVertex> vertices,
        ReadOnlySpan<SpriteBatchSection> sections,
        ReadOnlySpan<Texture> textures,
        Box2 viewport,
        Vec2 canvasSize)
    {
        flushCalls++;
        lastVertices = vertices.ToArray();
    }

    public void Dispose() { }

    internal void RecordUploadRegion(Vec2u origin, Vec2u size, ReadOnlySpan<byte> rgbaBytes)
    {
        uploadRegionCalls++;
        lastUploadRegion = (origin, size);
        lastUploadRegionBytes = rgbaBytes.ToArray();
    }

    internal void RecordDisposed(FontsTestTexture texture) => disposed.Add(texture);
}

/// <summary>Recording texture backend created by <see cref="FontsTestGraphics"/>.</summary>
internal class FontsTestTexture(FontsTestGraphics owner, Vec2u size) : ITextureBackend
{
    private TextureFilter magFilter = TextureFilter.Linear;
    private bool isDisposed;

    public Vec2u Size => size;
    public TextureOrigin Origin => TextureOrigin.TopLeft;
    public TextureFilter MagFilter => magFilter;
    public bool IsDisposed => isDisposed;

    public void SetSampling(TextureFilter minFilter, TextureFilter magFilter, TextureWrap wrapS, TextureWrap wrapT) =>
        this.magFilter = magFilter;

    public void Upload(ReadOnlySpan<byte> rgbaBytes, bool generateMipmaps) { }

    public void UploadRegion(Vec2u origin, Vec2u regionSize, ReadOnlySpan<byte> rgbaBytes) =>
        owner.RecordUploadRegion(origin, regionSize, rgbaBytes);

    public void Dispose()
    {
        if (isDisposed)
            return;

        isDisposed = true;
        owner.RecordDisposed(this);
    }
}
