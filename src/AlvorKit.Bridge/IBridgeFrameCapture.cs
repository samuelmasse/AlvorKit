namespace AlvorKit;

/// <summary>Optional dev-only frame capture adapter supplying a downsampled image snapshot for Player POV backdrops.</summary>
public interface IBridgeFrameCapture
{
    /// <summary>Captures the active framebuffer encoded as an image, scaled to at most <paramref name="maxWidth"/> pixels wide.</summary>
    bool TryCapture(int maxWidth, out BridgeCapturedImage image);
}
