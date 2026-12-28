namespace AlvorKit;

/// <summary>Identifies where a glyph bitmap lives inside an atlas texture and its placement geometry.</summary>
public class FontGlyphSlot
{
    private readonly FontGlyph glyph;
    private Texture texture;
    private Vec2u position;
    private Vec2 sourcePosition;
    private Vec2 sourceSize;
    private Vec2 displaySize;
    private Vec2 bearing;
    private uint glyphIndex;

    /// <summary>Gets the glyph metrics for this slot.</summary>
    public FontGlyph Glyph => glyph;

    /// <summary>Gets the top-left source origin in atlas texels.</summary>
    public Vec2 SourcePosition => sourcePosition;

    /// <summary>Gets the source bitmap dimensions in atlas texels.</summary>
    public Vec2 SourceSize => sourceSize;

    /// <summary>Gets the rendered glyph dimensions in target font pixels.</summary>
    public Vec2 DisplaySize => displaySize;

    /// <summary>Gets the glyph bearing relative to the pen baseline in target font pixels.</summary>
    public Vec2 Bearing => bearing;

    /// <summary>Gets or sets the FreeType glyph index represented by this slot.</summary>
    internal uint GlyphIndex
    {
        get => glyphIndex;
        set => glyphIndex = value;
    }

    /// <summary>Gets the atlas texture that stores the bitmap.</summary>
    public Texture Texture
    {
        get => texture;
        internal set => texture = value;
    }

    /// <summary>Gets the top-left integer atlas pixel coordinate of the glyph bitmap.</summary>
    public Vec2u Position
    {
        get => position;
        internal set
        {
            position = value;
            sourcePosition = value;
        }
    }

    /// <summary>Creates a glyph slot with zero FreeType glyph index.</summary>
    public FontGlyphSlot(FontGlyph glyph, Texture texture, Vec2u position) : this(glyph, texture, position, 0u) { }

    /// <summary>Creates a glyph slot backed by an integer atlas pixel origin.</summary>
    public FontGlyphSlot(FontGlyph glyph, Texture texture, Vec2u position, uint glyphIndex)
    {
        this.glyph = glyph;
        this.texture = texture;
        this.position = position;
        sourcePosition = position;
        sourceSize = glyph.Box;
        displaySize = glyph.Box;
        bearing = glyph.Bearing;
        this.glyphIndex = glyphIndex;
    }

    /// <summary>Creates a glyph slot backed by explicit subpixel atlas coordinates and scaled display metrics.</summary>
    internal FontGlyphSlot(
        FontGlyph glyph,
        Texture texture,
        Vec2 sourcePosition,
        Vec2 sourceSize,
        Vec2 displaySize,
        Vec2 bearing)
    {
        this.glyph = glyph;
        this.texture = texture;
        position = ((uint)MathF.Max(0f, MathF.Round(sourcePosition.X)), (uint)MathF.Max(0f, MathF.Round(sourcePosition.Y)));
        this.sourcePosition = sourcePosition;
        this.sourceSize = sourceSize;
        this.displaySize = displaySize;
        this.bearing = bearing;
    }
}
