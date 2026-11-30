namespace AlvorKit;

/// <summary>Describes one drawable run that fits within the backend's texture slot limit.</summary>
public struct SpriteBatchSection
{
    /// <summary>The first texture index in the batch-level texture span.</summary>
    public int TextureStart;

    /// <summary>The number of texture slots used by this section.</summary>
    public int TextureCount;

    /// <summary>The number of vertices in this section.</summary>
    public int Count;
}
