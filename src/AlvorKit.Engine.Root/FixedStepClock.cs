namespace AlvorKit;

/// <summary>Pure fixed-timestep accumulator that converts variable frame deltas into deterministic simulation ticks.</summary>
public struct FixedStepClock(double stepSeconds, double maxFrameDelta, int maxStepsPerFrame)
{
    private const double Epsilon = 1e-10;

    private readonly double stepSeconds = stepSeconds > 0
        ? stepSeconds
        : throw new ArgumentOutOfRangeException(nameof(stepSeconds), "Step duration must be positive.");
    private readonly double maxFrameDelta = maxFrameDelta > 0
        ? maxFrameDelta
        : throw new ArgumentOutOfRangeException(nameof(maxFrameDelta), "Max frame delta must be positive.");
    private readonly int maxStepsPerFrame = maxStepsPerFrame > 0
        ? maxStepsPerFrame
        : throw new ArgumentOutOfRangeException(nameof(maxStepsPerFrame), "Max steps per frame must be positive.");
    private double accumulator;
    private long ticks;

    /// <summary>Gets the duration of one fixed simulation step in seconds.</summary>
    public readonly double StepSeconds => stepSeconds;
    /// <summary>Gets the total number of completed fixed ticks.</summary>
    public readonly long Ticks => ticks;
    /// <summary>Gets the interpolation fraction [0, 1] toward the next fixed tick.</summary>
    public readonly float Fraction => stepSeconds > 0 ? (float)Math.Clamp(accumulator / stepSeconds, 0.0, 1.0) : 0f;

    /// <summary>Creates a fixed-step clock with a 0.25s frame-spike clamp and 8-step per-frame cap.</summary>
    public FixedStepClock(double stepSeconds) : this(stepSeconds, 0.25, 8) { }

    /// <summary>Accumulates frame time at unit speed and returns how many fixed ticks should execute.</summary>
    public int Accumulate(double deltaSeconds) => Accumulate(deltaSeconds, 1.0);

    /// <summary>Accumulates scaled frame time and returns how many fixed ticks should execute.</summary>
    public int Accumulate(double deltaSeconds, double timeScale)
    {
        var clamped = Math.Clamp(deltaSeconds, 0.0, maxFrameDelta) * Math.Max(0.0, timeScale);
        accumulator += clamped;
        var steps = 0;

        while (accumulator + (stepSeconds * Epsilon) >= stepSeconds && steps < maxStepsPerFrame)
        {
            accumulator = Math.Max(0.0, accumulator - stepSeconds);
            ticks++;
            steps++;
        }

        if (accumulator >= stepSeconds)
            accumulator %= stepSeconds;

        return steps;
    }

    /// <summary>Records additional completed ticks executed outside normal frame accumulation.</summary>
    public void AdvanceTicks(int count)
    {
        if (count > 0)
            ticks += count;
    }

    /// <summary>Resets accumulated remainder and completed tick count to zero.</summary>
    public void Reset()
    {
        accumulator = 0.0;
        ticks = 0;
    }
}
