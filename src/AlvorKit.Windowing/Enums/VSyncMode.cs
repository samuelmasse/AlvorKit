namespace AlvorKit;

/// <summary>Presentation synchronization modes controlling tearing, input latency, and GPU pacing.</summary>
public enum VSyncMode
{
    /// <summary>Immediate uncapped presentation; lowest latency and VRR-friendly, may tear above monitor refresh rate.</summary>
    Off = 0,

    /// <summary>Vertical blank synchronization (FIFO); tear-free and locked to monitor refresh rate.</summary>
    On = 1,
}
