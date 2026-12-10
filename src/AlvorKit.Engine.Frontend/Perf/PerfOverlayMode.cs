namespace AlvorKit;

/// <summary>Display density levels for the prebuilt engine performance overlay.</summary>
public enum PerfOverlayMode
{
    /// <summary>Overlay hidden; only lightweight per-frame ring recording runs.</summary>
    Off = 0,

    /// <summary>Single compact pill displaying live FPS, frame time, mini sparkline, and optional game badge.</summary>
    Micro = 1,

    /// <summary>Compact HUD card with scrolling frame/CPU graph, percentiles, GC/allocation counters, and game rows.</summary>
    Compact = 2,
}
