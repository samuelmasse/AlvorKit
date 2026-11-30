namespace AlvorKit;

/// <summary>Decodes PNG streams into top-left-origin RGBA8 image data.</summary>
[Root]
public class RootPngs
{
    /// <summary>Decodes a PNG without taking ownership of the stream.</summary>
    public ImageData Read(Stream stream)
    {
        var image = ImageResult.FromStream(stream, ColorComponents.RedGreenBlueAlpha);
        var source = MemoryMarshal.Cast<byte, Vec4u8>(image.Data.AsSpan());
        var pixels = source.ToArray();
        return new(new(image.Width, image.Height), pixels);
    }
}
