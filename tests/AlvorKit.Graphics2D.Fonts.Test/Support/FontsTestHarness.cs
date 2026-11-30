namespace AlvorKit;

/// <summary>Creates shared API-agnostic Graphics2D font test fixtures.</summary>
internal static class FontsTestHarness
{
    /// <summary>Creates a complete font context around fake graphics and FreeType backends.</summary>
    internal static (FontsTestGraphics Backend, FontsTestFt FreeType, SpriteBatch Batch, FontContext Context) CreateContext()
    {
        var backend = new FontsTestGraphics();
        var driver = new FontsTestFt();
        var batch = new SpriteBatch(backend);
        var context = new FontContext(backend, driver);
        return (backend, driver, batch, context);
    }
}
