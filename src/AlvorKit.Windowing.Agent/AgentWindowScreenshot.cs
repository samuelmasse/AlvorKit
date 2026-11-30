namespace AlvorKit;

/// <summary>Saves agent-host framebuffer captures for visual inspection.</summary>
/// <param name="capture">The graphics backend framebuffer reader used to obtain top-down RGBA8 bytes.</param>
/// <param name="save">Optional save callback for tests that avoid filesystem writes.</param>
[ExcludeFromCodeCoverage(Justification = "Reads a live graphics framebuffer and writes a PNG file.")]
internal class AgentWindowScreenshot(IFramebufferCapture capture, Action<IFramebufferCapture, Vec2u, string>? save)
{
    private readonly Action<IFramebufferCapture, Vec2u, string> save = save ?? SaveFramebuffer;

    /// <summary>Creates a screenshot saver using the default PNG file writer.</summary>
    internal AgentWindowScreenshot(IFramebufferCapture capture) : this(capture, null) { }

    /// <summary>Reads the current framebuffer and saves it as an RGBA PNG.</summary>
    internal void Save(Vec2u size, string path) => save(capture, size, path);

    /// <summary>Reads the current framebuffer and returns it as RGBA PNG bytes.</summary>
    internal byte[] Capture(Vec2u size)
    {
        var width = (int)Math.Max(1u, size.X);
        var height = (int)Math.Max(1u, size.Y);
        var pixels = capture.CaptureRgba(((uint)width, (uint)height));
        return EncodePng(pixels, width, height);
    }

    /// <summary>Reads the current framebuffer and saves it as an RGBA PNG.</summary>
    private static void SaveFramebuffer(IFramebufferCapture capture, Vec2u size, string path)
    {
        var width = (int)Math.Max(1u, size.X);
        var height = (int)Math.Max(1u, size.Y);
        var pixels = capture.CaptureRgba(((uint)width, (uint)height));
        SavePng(pixels, width, height, path);
    }

    /// <summary>Encodes already-read top-down RGBA framebuffer bytes as a PNG file.</summary>
    private static void SavePng(byte[] pixels, int width, int height, string path)
    {
        var directory = Path.GetDirectoryName(path);

        if (!string.IsNullOrWhiteSpace(directory))
            Directory.CreateDirectory(directory);

        File.WriteAllBytes(path, EncodePng(pixels, width, height));
    }

    /// <summary>Encodes top-down RGBA8 framebuffer bytes as PNG bytes.</summary>
    internal static byte[] EncodePng(byte[] pixels, int width, int height)
    {
        var png = PngBuilder.Create(width, height, true);

        for (var y = 0; y < height; y++)
            WriteRow(png, pixels, width, y);

        using var stream = new MemoryStream();
        png.Save(stream);
        return stream.ToArray();
    }

    /// <summary>Copies one top-down framebuffer row into the PNG builder.</summary>
    private static void WriteRow(PngBuilder png, byte[] pixels, int width, int y)
    {
        var row = y * width * 4;

        for (var x = 0; x < width; x++)
        {
            var pixel = row + x * 4;
            png.SetPixel(
                new Pixel(
                    pixels[pixel],
                    pixels[pixel + 1],
                    pixels[pixel + 2],
                    pixels[pixel + 3],
                    false),
                x,
                y);
        }
    }
}
