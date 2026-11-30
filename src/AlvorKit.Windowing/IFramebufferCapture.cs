namespace AlvorKit;

/// <summary>Captures top-down RGBA8 framebuffer pixels from the active graphics backend.</summary>
public interface IFramebufferCapture
{
    /// <summary>Reads the current drawable framebuffer into tightly packed top-down RGBA8 bytes.</summary>
    byte[] CaptureRgba(Vec2u size);
}
