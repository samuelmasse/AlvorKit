namespace AlvorKit;

/// <summary>Tests PNG-to-ICO generation and validation in <c>AlvorKit.Script.IconBuild</c>.</summary>
[TestClass]
public class IconBuilderTest
{
    /// <summary>Builds a seven-frame PNG-encoded ICO file readable by the engine decoder.</summary>
    [TestMethod]
    public void BuildProducesCanonicalMultiSizeIco()
    {
        using var workspace = TempWorkspace.Create("AlvorKit.Script.IconBuild");
        var sourcePng = Path.Combine(workspace.Root, "Icon.png");
        var outputIco = Path.Combine(workspace.Root, "out", "AppIcon.ico");
        var source = CreateGradientIcon(64);
        File.WriteAllBytes(sourcePng, IconPngEncoder.Encode(source));

        new IconBuilder().Build(IconBuildOptions.Create(sourcePng, outputIco));

        Assert.IsTrue(File.Exists(outputIco));
        var decoded = IconIcoDecoder.Decode(File.ReadAllBytes(outputIco));
        uint[] expectedSizes = [16, 24, 32, 48, 64, 128, 256];
        Assert.HasCount(expectedSizes.Length, decoded);

        for (var i = 0; i < expectedSizes.Length; i++)
            Assert.AreEqual(new Vec2u(expectedSizes[i], expectedSizes[i]), decoded[i].Size);
    }

    /// <summary>Rejects non-square and undersized icons clearly instead of stretching them.</summary>
    [TestMethod]
    public void ResizeRejectsNonSquareOrTooSmallImages()
    {
        var nonSquare = new IconImage(32, 16, new byte[32 * 16 * 4]);
        var tooSmall = new IconImage(8, 8, new byte[8 * 8 * 4]);

        Assert.ThrowsExactly<InvalidOperationException>(() => IconResampler.Resize(nonSquare, 32));
        Assert.ThrowsExactly<InvalidOperationException>(() => IconResampler.Resize(tooSmall, 16));
    }

    /// <summary>Fails with FileNotFoundException when the configured source PNG does not exist.</summary>
    [TestMethod]
    public void BuildRejectsMissingInputFile()
    {
        using var workspace = TempWorkspace.Create("AlvorKit.Script.IconBuild");
        var options = IconBuildOptions.Create(
            Path.Combine(workspace.Root, "Missing.png"),
            Path.Combine(workspace.Root, "AppIcon.ico"));

        Assert.ThrowsExactly<FileNotFoundException>(() => new IconBuilder().Build(options));
    }

    private static IconImage CreateGradientIcon(int size)
    {
        var pixels = new byte[size * size * 4];

        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                var offset = (y * size + x) * 4;
                pixels[offset] = (byte)(x * 4);
                pixels[offset + 1] = (byte)(y * 4);
                pixels[offset + 2] = 200;
                pixels[offset + 3] = 255;
            }
        }

        return new(size, size, pixels);
    }
}
