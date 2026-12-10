namespace AlvorKit;

/// <summary>Decodes a source PNG, resamples canonical icon frames, and writes a PNG-framed <c>.ico</c> file.</summary>
internal class IconBuilder
{
    /// <summary>Builds the destination <c>.ico</c> file from the configured source PNG.</summary>
    internal void Build(IconBuildOptions options)
    {
        if (!File.Exists(options.InputPath))
            throw new FileNotFoundException($"Icon source PNG was not found at '{options.InputPath}'.", options.InputPath);

        var source = DecodePng(File.ReadAllBytes(options.InputPath));
        var icoBytes = BuildBytes(source);
        WriteIfChanged(options.OutputPath, icoBytes);
    }

    /// <summary>Builds multi-size PNG-framed <c>.ico</c> bytes from an already-decoded RGBA8 source image.</summary>
    internal byte[] BuildBytes(IconImage source)
    {
        var sizes = IconResampler.StandardSizes;
        var frames = new (int Size, byte[] PngBytes)[sizes.Length];

        for (var i = 0; i < sizes.Length; i++)
        {
            var size = sizes[i];
            var resized = IconResampler.Resize(source, size);
            frames[i] = (size, IconPngEncoder.Encode(resized));
        }

        return IconIcoWriter.Write(frames);
    }

    /// <summary>Decodes raw PNG bytes into a top-down RGBA8 image.</summary>
    internal IconImage DecodePng(byte[] pngBytes)
    {
        var result = ImageResult.FromMemory(pngBytes, ColorComponents.RedGreenBlueAlpha);

        if (result.Width != result.Height)
            throw new InvalidOperationException($"Icon PNG must be square, but was {result.Width}x{result.Height}.");

        if (result.Width < 16)
            throw new InvalidOperationException($"Icon PNG must be at least 16x16, but was {result.Width}x{result.Height}.");

        return new(result.Width, result.Height, result.Data);
    }

    /// <summary>Writes <paramref name="bytes"/> to <paramref name="outputPath"/> when missing or changed.</summary>
    private static void WriteIfChanged(string outputPath, byte[] bytes)
    {
        var directory = Path.GetDirectoryName(outputPath);

        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);

        if (File.Exists(outputPath) && File.ReadAllBytes(outputPath).AsSpan().SequenceEqual(bytes))
            return;

        File.WriteAllBytes(outputPath, bytes);
    }
}
