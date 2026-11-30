namespace AlvorKit;

/// <summary>Adapts a capture delegate to <see cref="IFramebufferCapture"/>.</summary>
public class DelegateFramebufferCapture(Func<Vec2u, byte[]> capture) : IFramebufferCapture
{
    /// <inheritdoc />
    public byte[] CaptureRgba(Vec2u size) => capture(size);
}
