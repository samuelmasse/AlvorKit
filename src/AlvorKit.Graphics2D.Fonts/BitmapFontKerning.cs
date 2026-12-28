namespace AlvorKit;

/// <summary>Horizontal kerning offset between two adjacent Unicode scalars in native bitmap font pixels.</summary>
/// <param name="Left">Leading Unicode scalar.</param>
/// <param name="Right">Trailing Unicode scalar.</param>
/// <param name="Advance">Horizontal pen adjustment applied between <paramref name="Left"/> and <paramref name="Right"/>.</param>
public readonly record struct BitmapFontKerning(Rune Left, Rune Right, float Advance);
