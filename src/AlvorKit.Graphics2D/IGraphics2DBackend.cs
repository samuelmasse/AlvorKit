namespace AlvorKit;

/// <summary>Graphics-API backend that executes two-dimensional texture and sprite-batch operations.</summary>
public interface IGraphics2DBackend : IDisposable
{
    /// <summary>Gets the maximum number of distinct textures that can be sampled in one batched section.</summary>
    int MaxTextureSlots { get; }

    /// <summary>Creates an empty RGBA8 two-dimensional texture of the requested pixel dimensions.</summary>
    ITextureBackend CreateTexture(Vec2u size);

    /// <summary>Copies top-left-origin pixel rectangles from <paramref name="source"/> into <paramref name="destination"/>.</summary>
    void CopyTextureRegions(ITextureBackend source, ITextureBackend destination, ReadOnlySpan<TextureCopyRegion> regions);

    /// <summary>Flushes collected quad vertices and texture sections to the current target within <paramref name="viewport"/>.</summary>
    void Flush(
        ReadOnlySpan<SpriteBatchVertex> vertices,
        ReadOnlySpan<SpriteBatchSection> sections,
        ReadOnlySpan<Texture> textures,
        Box2 viewport,
        Vec2 canvasSize);
}
