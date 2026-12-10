namespace AlvorKit;

/// <summary>Captures downsampled 24-bit BMP framebuffer snapshots from the active graphics session for AlvorBridge.</summary>
/// <param name="capture">Graphics backend framebuffer capture interface.</param>
/// <param name="canvas">Active drawable canvas reporting the current framebuffer dimensions.</param>
internal class BridgeEngineFrameCapture(IFramebufferCapture capture, RootCanvas canvas) : IBridgeFrameCapture
{
    /// <inheritdoc />
    public bool TryCapture(int maxWidth, out BridgeCapturedImage image)
    {
        var size = canvas.Size;

        if (size.X == 0 || size.Y == 0)
        {
            image = default;
            return false;
        }

        if (capture is IScaledFramebufferCapture scaled)
        {
            if (!scaled.TryCaptureBgr24(size, maxWidth, BridgeBmpEncoder.HeaderSize, out var width, out var height, out var buffer))
            {
                image = default;
                return false;
            }

            image = BridgeBmpEncoder.WrapBottomUpBgr24(buffer, width, height);
            return true;
        }

        var rgba = capture.CaptureRgba(size);
        image = BridgeBmpEncoder.EncodeRgba(rgba, (int)size.X, (int)size.Y, maxWidth);
        return true;
    }
}
