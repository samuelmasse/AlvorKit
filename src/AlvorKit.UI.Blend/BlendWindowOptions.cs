namespace AlvorKit;

/// <summary>Configuration options for mounting a floating window with <see cref="BlendWindowFrame"/>.</summary>
public record BlendWindowOptions
{
    /// <summary>Gets the initial title displayed in the window header.</summary>
    public string Title { get; init; } = "";

    /// <summary>Gets the initial top-left offset in logical UI units within the windows layer.</summary>
    public Vec2 InitialPosition { get; init; }

    /// <summary>Gets the initial window dimensions in logical UI units.</summary>
    public Vec2 InitialSize { get; init; } = (320f, 240f);

    /// <summary>Gets the minimum allowed window dimensions in logical UI units.</summary>
    public Vec2 MinSize { get; init; } = (160f, 100f);

    /// <summary>Gets the maximum allowed window dimensions in logical UI units.</summary>
    public Vec2 MaxSize { get; init; } = (float.PositiveInfinity, float.PositiveInfinity);

    /// <summary>Gets which edges and corners expose interactive resize handles.</summary>
    public BlendWindowResizeEdges ResizeEdges { get; init; } = BlendWindowResizeEdges.All;

    /// <summary>Gets the optional shared z-order deck used by <see cref="BlendWindowHandle.Focus"/>.</summary>
    public BlendWindowDeck? Deck { get; init; }

    /// <summary>Gets visibility, drag, close, pin, and clamping flags for this window.</summary>
    public BlendWindowFlags Flags { get; init; } = BlendWindowFlags.Default;
}
