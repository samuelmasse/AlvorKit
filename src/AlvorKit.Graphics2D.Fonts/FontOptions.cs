namespace AlvorKit;

/// <summary>Describes the face source, index, and magnification filter used when opening a font.</summary>
public class FontOptions
{
    private readonly TextureFilter magFilter = TextureFilter.Linear;
    private readonly string? file;
    private readonly ReadOnlyMemory<byte>? data;
    private readonly int index;

    /// <summary>Gets the sampling filter used when a glyph is enlarged.</summary>
    public TextureFilter MagFilter { get => magFilter; init => magFilter = value; }

    /// <summary>Gets the filesystem path for a file-backed font face.</summary>
    public string? File { get => file; init => file = value; }

    /// <summary>Gets caller-owned bytes to copy into native memory for a memory-backed font face.</summary>
    public ReadOnlyMemory<byte>? Data { get => data; init => data = value; }

    /// <summary>Gets the face index inside a font collection.</summary>
    public int Index { get => index; init => index = value; }
}
