namespace AlvorKit;

/// <summary>One interleaved vertex consumed by a two-dimensional sprite batch backend.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct SpriteBatchVertex(Vec2 position, Vec4 color, Vec2 texCoord, float texIndex)
{
    /// <summary>The byte size of one interleaved vertex.</summary>
    public const int Size = sizeof(float) * 9;

    /// <summary>The normalized clip-space position.</summary>
    public Vec2 Position = position;

    /// <summary>The per-vertex tint color.</summary>
    public Vec4 Color = color;

    /// <summary>The top-left-origin normalized texture coordinate.</summary>
    public Vec2 TexCoord = texCoord;

    /// <summary>The texture-slot index encoded for the fragment shader.</summary>
    public float TexIndex = texIndex;

    /// <summary>Creates one sprite vertex with slot index zero.</summary>
    public SpriteBatchVertex(Vec2 position, Vec4 color, Vec2 texCoord)
        : this(position, color, texCoord, 0f) { }
}
