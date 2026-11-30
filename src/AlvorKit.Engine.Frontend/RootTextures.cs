namespace AlvorKit;

/// <summary>Loads and caches textures created through the active two-dimensional graphics backend.</summary>
[Root]
public class RootTextures(RootPngs pngs, RootFiles files, IGraphics2DBackend graphics)
{
    private readonly Dictionary<string, Texture2D> textures = [];

    /// <summary>Gets or loads a nearest-filtered RGBA8 texture from a relative resource path.</summary>
    public Texture2D this[string path]
    {
        get
        {
            if (textures.TryGetValue(path, out var texture))
                return texture;

            using var stream = files.OpenRead(path);
            var image = pngs.Read(stream);
            texture = new Texture2D(graphics, (Vec2u)image.Size)
            {
                Pixels = image.Pixels.Span,
                MagFilter = TextureFilter.Nearest,
                MinFilter = TextureFilter.Nearest,
                WrapS = TextureWrap.ClampToEdge,
                WrapT = TextureWrap.ClampToEdge
            };
            textures.Add(path, texture);
            return texture;
        }
    }

    /// <summary>Disposes all cached textures and clears the texture cache.</summary>
    public void Unload()
    {
        foreach (var texture in textures.Values)
            texture.Dispose();

        textures.Clear();
    }
}
