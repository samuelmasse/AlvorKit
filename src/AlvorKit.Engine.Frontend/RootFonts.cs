namespace AlvorKit;

/// <summary>Loads and caches resource fonts and owns fonts opened from embedded data.</summary>
[Root]
public class RootFonts(RootFontPacking packing, Ft ft, RootFiles files, IGraphics2DBackend graphics)
{
    private readonly FontCollection fonts = new(packing, ft, graphics);
    private readonly Dictionary<string, Font> loaded = [];

    /// <summary>Gets or loads a font from a relative resource path.</summary>
    public Font this[string path]
    {
        get
        {
            if (loaded.TryGetValue(path, out var font))
                return font;

            font = Open(new() { File = path });
            loaded.Add(path, font);
            return font;
        }
    }

    /// <summary>Opens resource paths through this owner's files, or uses supplied font bytes directly.</summary>
    public Font Open(FontOptions options)
    {
        if (options.File is { } path)
            options = new() { Data = files.ReadAllBytes(path), Index = options.Index, MagFilter = options.MagFilter };

        return fonts.Open(options);
    }

    /// <summary>Releases all cached fonts and atlas textures.</summary>
    public void Unload()
    {
        fonts.Unload();
        loaded.Clear();
    }
}
