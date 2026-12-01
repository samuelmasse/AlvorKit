namespace AlvorKit;

/// <summary>Active graphics runtime session bound to one window and engine root scope.</summary>
public interface IGraphicsSession : IGraphicsPresenter, IFramebufferCapture, IDisposable
{
    /// <summary>Gets the two-dimensional graphics backend owned by this session.</summary>
    IGraphics2DBackend Graphics2D { get; }

    /// <summary>Gets the clip-space depth range used by this graphics API.</summary>
    ProjectionDepthRange DepthRange { get; }

    /// <summary>Gets the vertical storage origin of offscreen render-target color attachments for this graphics API.</summary>
    TextureOrigin RenderTargetOrigin { get; }

    /// <summary>Clears the active backbuffer color and depth attachments.</summary>
    void Clear(Vec4 color);

    /// <summary>Runs per-frame deferred maintenance such as retiring completed GPU resources.</summary>
    void OnFrame();

    /// <summary>Begins rendering a new frame for <paramref name="canvasSize"/>; returns <c>false</c> to skip drawing.</summary>
    bool BeginFrame(Vec2u canvasSize);
}
