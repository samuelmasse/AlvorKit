namespace AlvorKit;

/// <summary>Runs the root two-dimensional drawing pass for state and scripts.</summary>
[Root]
[ExcludeFromCodeCoverage]
public class RootGraphics2D(
    RootCanvas canvas,
    RootState state,
    RootScripts scripts,
    RootFonts fonts,
    RootFontPacking fontPacking,
    RootSprites sprites)
{
    /// <summary>Releases root-owned fonts and sprite batch resources.</summary>
    public void Unload()
    {
        fonts.Unload();
        sprites.Dispose();
    }

    /// <summary>Packs pending font atlases and flushes two-dimensional state and script passes.</summary>
    public void Render()
    {
        fontPacking.Pack();

        sprites.Begin(canvas.Size);
        state.Current.Draw();
        End(null);

        scripts.Dispatch(this, static (script, graphics) => graphics.DrawScript(script));
    }

    private void DrawScript(Script script)
    {
        var viewport = script.DrawViewport;
        sprites.Begin(script.DrawArea ?? viewport?.Size ?? canvas.Size);
        script.Draw();
        End(viewport);
    }

    private void End(Box2? viewport)
    {
        var physical = canvas.Size;
        var resolved = viewport ?? new Box2(Vec2.Zero, physical);
        sprites.End(resolved, physical);
    }
}
