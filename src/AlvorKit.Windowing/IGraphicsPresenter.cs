namespace AlvorKit;

/// <summary>Presents completed frames and applies vertical synchronization for a graphics backend.</summary>
public interface IGraphicsPresenter
{
    /// <summary>Presents the rendered frame to the window surface.</summary>
    void Present();

    /// <summary>Applies vertical synchronization state for subsequent presents.</summary>
    void SetVSync(bool enabled);
}
