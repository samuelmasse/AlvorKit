namespace AlvorKit;

/// <summary>Owns a FreeType face and its glyph atlases for all requested sizes.</summary>
public class Font : IDisposable
{
    private readonly FontFace face;
    private readonly FontAtlasList atlases;
    private readonly Dictionary<int, FontSize> sizes = [];
    private readonly Ft ft;

    /// <summary>Gets the current atlas textures used by this font.</summary>
    public ReadOnlySpan<Texture> Textures => atlases.Textures;

    /// <summary>Creates a font from a file path.</summary>
    public Font(FontContext context, string file) : this(context, new FontOptions { File = file }) { }

    /// <summary>Creates a font from caller-owned bytes copied into native memory for the font lifetime.</summary>
    public Font(FontContext context, ReadOnlySpan<byte> data)
        : this(context, new FontFace(context.FreeType, context.Library, data, 0), TextureFilter.Linear) { }

    /// <summary>Creates a font from explicit options.</summary>
    public Font(FontContext context, FontOptions options)
        : this(context, new FontFace(context.FreeType, context.Library, options), options.MagFilter) { }

    private Font(FontContext context, FontFace face, TextureFilter magFilter)
    {
        ft = context.FreeType;
        this.face = face;
        atlases = new FontAtlasList(context, magFilter);
    }

    /// <summary>Gets or creates a font-size cache for the requested pixel height.</summary>
    public FontSize Size(int size)
    {
        if (sizes.TryGetValue(size, out var cached))
            return cached;

        var created = new FontSize(ft, face, atlases, size);
        sizes.Add(size, created);
        return created;
    }

    /// <summary>Repacks atlases that became full after glyph insertion attempts.</summary>
    public void Pack() => atlases.Pack();

    /// <summary>Repacks every atlas with pending, unpacked placement.</summary>
    public void ForcePack() => atlases.ForcePack();

    /// <summary>Releases the FreeType face and its atlas textures.</summary>
    public void Dispose()
    {
        atlases.Dispose();
        face.Dispose();
    }
}
