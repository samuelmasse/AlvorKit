namespace AlvorKit;

/// <summary>Handles framebuffer capture GET endpoints (<c>/frame.bmp</c> and <c>/frame.png</c>).</summary>
internal static class BridgeFrameDispatcher
{
    private const int DefaultFrameWidth = 1280;
    private const int MinFrameWidth = 64;
    private const int MaxFrameWidth = 1920;
    private const int MaxFrameWarmupAttempts = 4;

    /// <summary>Captures a downsampled framebuffer image on the frame thread and writes it as BMP or PNG.</summary>
    internal static async Task WriteFrameCaptureAsync(
        Stream stream,
        InjectorScopeGraph graph,
        BridgeExtensions extensions,
        BridgeFramePump? framePump,
        long scopeId,
        BridgeHttpRequest request,
        bool asPng,
        CancellationToken cancellationToken)
    {
        if (BridgeEntInspector.FindScopeNode(graph, scopeId) == null)
        {
            await BridgeHttp.WriteJsonAsync(
                stream, 404, "Not Found", new { error = $"Unknown scope id '{scopeId}'." }, cancellationToken);
            return;
        }

        if (!extensions.HasFrameCapture)
        {
            await BridgeHttp.WriteJsonAsync(
                stream, 404, "Not Found", new { error = "Framebuffer capture is not available for this host." }, cancellationToken);
            return;
        }

        var rawWidth = request.GetQueryInt64("maxWidth");
        var maxWidth = rawWidth <= 0 ? DefaultFrameWidth : (int)Math.Clamp(rawWidth, MinFrameWidth, MaxFrameWidth);
        BridgeCapturedImage? captured = null;

        try
        {
            Func<BridgeCapturedImage?> work = () => extensions.TryCaptureFrame(maxWidth, out var image) ? image : null;
            var attempts = framePump != null ? MaxFrameWarmupAttempts : 1;

            for (var i = 0; i < attempts; i++)
            {
                captured = framePump != null ? await framePump.InvokeAsync(work, cancellationToken) : work();

                if (captured.HasValue)
                    break;
            }
        }
        catch (TimeoutException exception)
        {
            await BridgeHttp.WriteJsonAsync(stream, 503, "Service Unavailable", new { error = exception.Message }, cancellationToken);
            return;
        }

        if (!captured.HasValue)
        {
            await BridgeHttp.WriteJsonAsync(stream, 204, "No Content", new { status = "warming_up" }, cancellationToken);
            return;
        }

        var payload = captured.Value;

        if (asPng && !payload.ContentType.Equals("image/png", StringComparison.OrdinalIgnoreCase))
            payload = BridgePngEncoder.FromBmp(payload.Bytes);

        await BridgeHttp.WriteResponseAsync(stream, 200, "OK", payload.ContentType, payload.Bytes, null, cancellationToken);
    }
}
