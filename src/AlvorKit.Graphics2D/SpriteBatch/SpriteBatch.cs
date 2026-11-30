namespace AlvorKit;

/// <summary>Batches textured quads into indexed draw sections flushed through an <see cref="IGraphics2DBackend"/>.</summary>
public class SpriteBatch : IDisposable
{
    private readonly IGraphics2DBackend backend;
    private readonly Texture2D texture;
    private readonly SpriteBatchCanvas canvas = new();
    private readonly SpriteBatchVertices vertices;
    private readonly SpriteBatchWriter writer;
    private bool started;

    /// <summary>Gets the writer used to enqueue draw calls between <see cref="Begin"/> and <see cref="End()"/>.</summary>
    public SpriteBatchWriter Writer => writer;

    /// <summary>Creates a sprite batch backed by the supplied graphics backend.</summary>
    public SpriteBatch(IGraphics2DBackend backend)
    {
        this.backend = backend;
        texture = new Texture2D(backend, (1u, 1u)) { Pixels = [(0xFF, 0xFF, 0xFF, 0xFF)] };
        vertices = new SpriteBatchVertices(backend.MaxTextureSlots);
        writer = new SpriteBatchWriter(texture, canvas, vertices);
    }

    /// <summary>Begins collecting draw calls for a canvas with the supplied pixel size.</summary>
    public void Begin(Vec2 size)
    {
        if (started)
            throw new InvalidOperationException("Cannot begin sprite batch when it is already started.");

        canvas.Size = size;
        writer.Clip = null;
        started = true;
    }

    /// <summary>Flushes the queued draw calls to the full canvas viewport and ends the current batch.</summary>
    public void End() => End(new(Vec2.Zero, canvas.Size), canvas.Size);

    /// <summary>Flushes the queued draw calls to the supplied physical top-left viewport and ends the current batch.</summary>
    public void End(Box2 viewport, Vec2 physicalCanvasSize)
    {
        if (!started)
            throw new InvalidOperationException("Cannot end sprite batch when it has not been started.");

        if (vertices.VertexCount > 0)
            backend.Flush(vertices.Vertices, vertices.Sections, vertices.Textures, viewport, physicalCanvasSize);

        vertices.Reset();
        started = false;
    }

    /// <summary>Deletes the default white texture owned by this sprite batch.</summary>
    public void Dispose() => texture.Dispose();
}
