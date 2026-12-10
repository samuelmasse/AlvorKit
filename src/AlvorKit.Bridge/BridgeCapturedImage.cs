namespace AlvorKit;

/// <summary>Encoded framebuffer snapshot returned by <see cref="IBridgeFrameCapture"/>.</summary>
/// <param name="ContentType">MIME content type such as <c>image/bmp</c> or <c>image/png</c>.</param>
/// <param name="Bytes">Complete encoded image payload bytes.</param>
public readonly record struct BridgeCapturedImage(string ContentType, byte[] Bytes);
