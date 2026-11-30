namespace AlvorKit;

/// <summary>Owns all atlas textures for one font and chooses a fitting atlas for new glyphs.</summary>
internal class FontAtlasList : IDisposable
{
    private readonly FontContext context;
    private readonly TextureFilter magFilter;
    private readonly List<FontAtlas> atlases;
    private Texture[] textures = [];

    /// <summary>Gets the current atlas textures.</summary>
    public ReadOnlySpan<Texture> Textures
    {
        get
        {
            if (textures.Length < atlases.Count)
                Array.Resize(ref textures, atlases.Count * 2);

            for (var i = 0; i < atlases.Count; i++)
                textures[i] = atlases[i].Tablet.Texture;

            return new ReadOnlySpan<Texture>(textures, 0, atlases.Count);
        }
    }

    /// <summary>Creates the first empty atlas.</summary>
    internal FontAtlasList(FontContext context, TextureFilter magFilter)
    {
        this.context = context;
        this.magFilter = magFilter;
        atlases = [new FontAtlas(context, magFilter)];
    }

    /// <summary>Repacks atlases that were marked full by a failed fitting attempt.</summary>
    internal void Pack()
    {
        foreach (var atlas in atlases)
        {
            if (atlas.Full && !atlas.Packed)
                atlas.Pack();
        }
    }

    /// <summary>Repacks every atlas with pending, unpacked placement.</summary>
    internal void ForcePack()
    {
        foreach (var atlas in atlases)
        {
            if (!atlas.Packed)
                atlas.Pack();
        }
    }

    /// <summary>Finds an atlas that fits the glyph, creating a new atlas when needed.</summary>
    internal FontAtlas FindFitting(FontGlyph glyph)
    {
        foreach (var atlas in atlases)
        {
            if (atlas.Fits(glyph))
                return atlas;

            atlas.Full = true;
        }

        var newAtlas = new FontAtlas(context, magFilter);
        atlases.Add(newAtlas);
        return newAtlas;
    }

    /// <summary>Deletes all atlas textures.</summary>
    public void Dispose()
    {
        foreach (var atlas in atlases)
            atlas.Dispose();
    }
}
