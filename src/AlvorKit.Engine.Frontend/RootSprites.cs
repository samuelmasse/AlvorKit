namespace AlvorKit;

/// <summary>Root-owned sprite batch used by two-dimensional engine drawing.</summary>
[Root]
[ExcludeFromCodeCoverage]
public class RootSprites(SpriteBatch spriteBatch)
{
    /// <summary>Gets the writer used to append sprite and primitive draw commands.</summary>
    public SpriteBatchWriter Batch => spriteBatch.Writer;

    /// <summary>Starts collecting draw commands for a canvas or draw area.</summary>
    internal void Begin(Vec2 size) => spriteBatch.Begin(size);

    /// <summary>Flushes collected draw commands to the full canvas.</summary>
    internal void End() => spriteBatch.End();

    /// <summary>Flushes collected draw commands to the supplied top-left physical viewport.</summary>
    internal void End(Box2 viewport, Vec2 physicalCanvasSize) => spriteBatch.End(viewport, physicalCanvasSize);

    /// <summary>Releases sprite batch resources.</summary>
    internal void Dispose() => spriteBatch.Dispose();
}
