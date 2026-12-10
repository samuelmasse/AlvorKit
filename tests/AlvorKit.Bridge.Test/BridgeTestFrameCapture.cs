namespace AlvorKit;

/// <summary>Test framebuffer capture adapter generating a deterministic solid RGBA image encoded as BMP.</summary>
internal class BridgeTestFrameCapture : IBridgeFrameCapture
{
    /// <inheritdoc />
    public bool TryCapture(int maxWidth, out BridgeCapturedImage image)
    {
        const int Width = 16;
        const int Height = 8;
        var rgba = new byte[Width * Height * 4];

        for (var i = 0; i < rgba.Length; i += 4)
        {
            rgba[i] = 200;
            rgba[i + 1] = 100;
            rgba[i + 2] = 50;
            rgba[i + 3] = 255;
        }

        image = BridgeBmpEncoder.EncodeRgba(rgba, Width, Height, maxWidth);
        return true;
    }
}
