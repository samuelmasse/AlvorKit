namespace AlvorKit;

/// <summary>Encodes top-down RGBA8 icon images into standard PNG byte arrays.</summary>
internal static class IconPngEncoder
{
    /// <summary>Encodes <paramref name="image"/> as a 32-bit RGBA PNG payload.</summary>
    internal static byte[] Encode(IconImage image)
    {
        var builder = PngBuilder.Create(image.Width, image.Height, true);
        var pixels = image.Rgba;

        for (var y = 0; y < image.Height; y++)
        {
            var rowOffset = y * image.Width * 4;

            for (var x = 0; x < image.Width; x++)
            {
                var offset = rowOffset + x * 4;
                builder.SetPixel(
                    new Pixel(pixels[offset], pixels[offset + 1], pixels[offset + 2], pixels[offset + 3], false),
                    x,
                    y);
            }
        }

        using var stream = new MemoryStream();
        builder.Save(stream);
        return stream.ToArray();
    }
}
