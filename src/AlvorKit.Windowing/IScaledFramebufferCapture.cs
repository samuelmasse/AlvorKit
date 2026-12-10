namespace AlvorKit;

/// <summary>Captures GPU-downscaled bottom-up 24-bit BGR scanlines asynchronously without stalling the GPU pipeline.</summary>
public interface IScaledFramebufferCapture
{
    /// <summary>
    /// Copies the latest completed GPU-downscaled bottom-up BGR24 frame (4-byte aligned rows) into a buffer with
    /// <paramref name="leadingOffset"/> leading header bytes reserved, and schedules the next async readback.
    /// </summary>
    /// <returns><see langword="true"/> when a completed frame was copied; <see langword="false"/> while warming up.</returns>
    bool TryCaptureBgr24(
        Vec2u sourceSize,
        int maxWidth,
        int leadingOffset,
        out int width,
        out int height,
        out byte[] buffer);
}
