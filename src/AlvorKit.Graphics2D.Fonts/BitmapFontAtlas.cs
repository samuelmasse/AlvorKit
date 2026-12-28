namespace AlvorKit;

/// <summary>Pre-baked bitmap font atlas supplying textures, glyph metrics, and kerning without FreeType.</summary>
public class BitmapFontAtlas : IDisposable
{
    private readonly Texture[] textures;
    private readonly Dictionary<Rune, BitmapFontGlyph> glyphs;
    private readonly Dictionary<ulong, float> kernings;
    private readonly FontSizeMetrics metrics;
    private readonly int nativeSize;
    private readonly BitmapFontGlyph? fallbackGlyph;
    private readonly bool ownsTextures;

    /// <summary>Gets the pre-baked atlas textures referenced by this font.</summary>
    public ReadOnlySpan<Texture> Textures => textures;

    /// <summary>Gets the native pixel height represented by this bitmap atlas.</summary>
    public int NativeSize => nativeSize;

    /// <summary>Gets the native font-wide baseline metrics for this bitmap atlas.</summary>
    public FontSizeMetrics Metrics => metrics;

    /// <summary>Gets whether disposing the owning <see cref="Font"/> or atlas disposes <see cref="Textures"/>.</summary>
    public bool OwnsTextures => ownsTextures;

    /// <summary>Creates a single-texture bitmap atlas with no kerning that owns its <paramref name="texture"/>.</summary>
    public BitmapFontAtlas(
        Texture texture,
        int nativeSize,
        FontSizeMetrics metrics,
        ReadOnlySpan<BitmapFontGlyph> glyphs)
        : this([texture], nativeSize, metrics, glyphs, [], true) { }

    /// <summary>Creates a single-texture bitmap atlas with explicit kerning pairs and texture ownership.</summary>
    public BitmapFontAtlas(
        Texture texture,
        int nativeSize,
        FontSizeMetrics metrics,
        ReadOnlySpan<BitmapFontGlyph> glyphs,
        ReadOnlySpan<BitmapFontKerning> kernings,
        bool ownsTextures)
        : this([texture], nativeSize, metrics, glyphs, kernings, ownsTextures) { }

    /// <summary>Creates a multi-texture bitmap atlas with explicit glyph metrics, kerning pairs, and texture ownership.</summary>
    public BitmapFontAtlas(
        ReadOnlySpan<Texture> textures,
        int nativeSize,
        FontSizeMetrics metrics,
        ReadOnlySpan<BitmapFontGlyph> glyphs,
        ReadOnlySpan<BitmapFontKerning> kernings,
        bool ownsTextures)
    {
        if (textures.IsEmpty)
            throw new ArgumentException("Bitmap font atlas requires at least one texture.", nameof(textures));

        if (nativeSize <= 0)
            throw new ArgumentOutOfRangeException(nameof(nativeSize), "Native pixel size must be positive.");

        this.textures = [.. textures];
        this.nativeSize = nativeSize;
        this.metrics = metrics;
        this.ownsTextures = ownsTextures;
        this.glyphs = [];

        for (var i = 0; i < glyphs.Length; i++)
        {
            var glyph = glyphs[i];

            if ((uint)glyph.TextureIndex >= (uint)this.textures.Length)
                throw new ArgumentOutOfRangeException(nameof(glyphs), "Glyph texture index is out of range.");

            this.glyphs[glyph.Char] = glyph;
        }

        this.kernings = [];

        for (var i = 0; i < kernings.Length; i++)
        {
            var pair = kernings[i];
            this.kernings[KerningKey(pair.Left, pair.Right)] = pair.Advance;
        }

        if (this.glyphs.TryGetValue(new Rune(0xFFFD), out var replacement))
            fallbackGlyph = replacement;
        else if (this.glyphs.TryGetValue(new Rune('?'), out var question))
            fallbackGlyph = question;
    }

    /// <summary>Attempts to resolve glyph metrics for <paramref name="character"/> or the atlas fallback glyph.</summary>
    public bool TryGetGlyph(Rune character, out BitmapFontGlyph glyph)
    {
        if (glyphs.TryGetValue(character, out glyph))
            return true;

        if (fallbackGlyph.HasValue)
        {
            glyph = fallbackGlyph.Value;
            return true;
        }

        glyph = default;
        return false;
    }

    /// <summary>Gets the native-pixel horizontal kerning adjustment between <paramref name="left"/> and <paramref name="right"/>.</summary>
    public float GetKerning(Rune left, Rune right) =>
        kernings.TryGetValue(KerningKey(left, right), out var advance) ? advance : 0f;

    /// <summary>Disposes owned atlas textures when <see cref="OwnsTextures"/> is enabled.</summary>
    public void Dispose()
    {
        if (!ownsTextures)
            return;

        for (var i = 0; i < textures.Length; i++)
            textures[i].Dispose();
    }

    private static ulong KerningKey(Rune left, Rune right) => ((ulong)(uint)left.Value << 32) | (uint)right.Value;
}
