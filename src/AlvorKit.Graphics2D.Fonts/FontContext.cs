namespace AlvorKit;

/// <summary>Shares FreeType and graphics-backend atlas staging resources between fonts.</summary>
public class FontContext(IGraphics2DBackend graphics, Ft ft) : IDisposable
{
    private readonly FontLibrary library = new(ft);
    private FontTablet scratchTablet = new(graphics, TextureFilter.Linear);

    /// <summary>Gets the graphics backend used for atlas uploads and repacking.</summary>
    internal IGraphics2DBackend Graphics => graphics;

    /// <summary>Gets the FreeType binding used by opened fonts.</summary>
    internal Ft FreeType => ft;

    /// <summary>Gets the FreeType library lifetime owner.</summary>
    internal FontLibrary Library => library;

    /// <summary>Gets the scratch atlas tablet swapped during repacking.</summary>
    internal ref FontTablet ScratchTablet => ref scratchTablet;

    /// <summary>Releases the scratch tablet and FreeType library after its fonts are disposed.</summary>
    public void Dispose()
    {
        scratchTablet.Dispose();
        library.Dispose();
    }
}
