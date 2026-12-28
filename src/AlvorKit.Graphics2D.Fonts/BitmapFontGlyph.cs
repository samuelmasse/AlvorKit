namespace AlvorKit;

/// <summary>Atlas rectangle and baseline metrics for one glyph inside a pre-baked <see cref="BitmapFontAtlas"/>.</summary>
/// <param name="Char">Unicode scalar represented by this glyph.</param>
/// <param name="TextureIndex">Zero-based index into <see cref="BitmapFontAtlas.Textures"/>.</param>
/// <param name="SubPosition">Top-left texel origin inside the atlas texture.</param>
/// <param name="SubSize">Glyph bitmap dimensions in atlas texels.</param>
/// <param name="Bearing">Glyph bearing relative to the pen baseline in native font pixels.</param>
/// <param name="Advance">Horizontal pen advance in native font pixels.</param>
public readonly record struct BitmapFontGlyph(
    Rune Char,
    int TextureIndex,
    Vec2 SubPosition,
    Vec2 SubSize,
    Vec2 Bearing,
    float Advance);
