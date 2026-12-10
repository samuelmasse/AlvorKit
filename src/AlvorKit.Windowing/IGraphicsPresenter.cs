namespace AlvorKit;

/// <summary>Presents completed frames and applies presentation synchronization for a graphics backend.</summary>
public interface IGraphicsPresenter
{
    /// <summary>Presents the rendered frame to the window surface.</summary>
    void Present();

    /// <summary>Applies presentation synchronization mode for subsequent presents.</summary>
    void SetVSyncMode(VSyncMode mode);
}
