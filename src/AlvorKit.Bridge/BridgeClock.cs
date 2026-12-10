namespace AlvorKit;

/// <summary>Snapshot of the live simulation clock exposed by <see cref="IBridgeClockControl"/>.</summary>
/// <param name="Available">Whether a simulation clock is currently active and controllable.</param>
/// <param name="Paused">Whether simulation time advancement is currently paused.</param>
/// <param name="TimeScale">Current simulation speed multiplier (1.0 is real-time).</param>
/// <param name="TickCount">Cumulative simulation ticks executed by the active world, if tracked.</param>
/// <param name="SimulationSeconds">Elapsed simulation seconds in the active world, if tracked.</param>
public record BridgeClockState(
    bool Available,
    bool Paused,
    float TimeScale,
    long TickCount,
    double SimulationSeconds)
{
    /// <summary>Default state returned when no clock control is registered or active.</summary>
    public static readonly BridgeClockState Unavailable = new(false, false, 1f, 0, 0);
}

/// <summary>Mutation command applied to <see cref="IBridgeClockControl"/>.</summary>
/// <param name="Paused">Optional pause state to apply (true to pause, false to resume).</param>
/// <param name="TimeScale">Optional positive speed multiplier to apply.</param>
/// <param name="StepTicks">Optional positive number of discrete simulation ticks to advance immediately.</param>
public readonly record struct BridgeClockCommand(bool? Paused, float? TimeScale, int? StepTicks);

/// <summary>Optional dev-only hook enabling pause, single-step, and time-scale control via AlvorBridge.</summary>
public interface IBridgeClockControl
{
    /// <summary>Reads the current simulation clock state on the frame thread.</summary>
    BridgeClockState ReadState();

    /// <summary>Applies <paramref name="command"/> on the frame thread and returns the updated state.</summary>
    BridgeClockState Apply(BridgeClockCommand command);
}
