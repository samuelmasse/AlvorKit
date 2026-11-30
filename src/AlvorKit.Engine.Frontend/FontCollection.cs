namespace AlvorKit;

/// <summary>Owns a collection's native fonts and registers them for rendering-time atlas packing.</summary>
public class FontCollection(RootFontPacking packing, Ft ft, IGraphics2DBackend graphics)
{
    private readonly List<Font> fonts = [];
    private FontContext? context;

    /// <summary>Opens a font and creates shared native and GPU atlas resources on first use.</summary>
    public Font Open(FontOptions options)
    {
        context ??= new(graphics, ft);
        var font = new Font(context, options);
        fonts.Add(font);
        packing.Register(font);
        return font;
    }

    /// <summary>Unregisters and releases this collection's fonts, atlas textures, and FreeType context.</summary>
    public void Unload()
    {
        foreach (var font in fonts)
        {
            packing.Unregister(font);
            font.Dispose();
        }

        fonts.Clear();
        context?.Dispose();
        context = null;
    }
}
