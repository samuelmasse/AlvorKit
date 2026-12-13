namespace AlvorKit;

/// <summary>
/// Snaps noisy compositor wakeup deltas to the exact display period when VSync is demonstrably locked to target refresh,
/// keeping update motion smooth without masking real slowdowns, dropped vblanks, or VRR frame-rate changes.
/// </summary>
internal class VSyncDeltaSnapper
{
    private const int WindowSize = 8;
    private const double AverageToleranceRatio = 0.05;
    private const double MinSampleRatio = 0.25;
    private const double MaxSampleRatio = 1.55;

    private readonly double[] samples = new double[WindowSize];
    private SnapState state;

    /// <summary>Resets accumulated rolling frame samples.</summary>
    internal void Reset()
    {
        state.SampleSum = 0d;
        state.Count = 0;
        state.Head = 0;
        state.LastTargetHz = 0;
    }

    /// <summary>
    /// Returns the exact <c>1 / targetHz</c> period when <paramref name="vsyncEnabled"/> is active and the rolling
    /// average matches <paramref name="targetHz"/> within tolerance; otherwise returns <paramref name="rawDelta"/> unchanged.
    /// </summary>
    internal double Smooth(double rawDelta, bool vsyncEnabled, int targetHz)
    {
        if (!vsyncEnabled || targetHz <= 0 || !double.IsFinite(rawDelta) || rawDelta <= 0d)
        {
            Reset();
            return rawDelta;
        }

        if (targetHz != state.LastTargetHz)
        {
            Reset();
            state.LastTargetHz = targetHz;
        }

        var period = 1d / targetHz;
        RecordSample(rawDelta);

        if (state.Count < WindowSize)
            return rawDelta;

        var average = state.SampleSum / WindowSize;

        if (Math.Abs(average - period) > period * AverageToleranceRatio)
            return rawDelta;

        if (rawDelta < period * MinSampleRatio || rawDelta > period * MaxSampleRatio)
            return rawDelta;

        return period;
    }

    private void RecordSample(double rawDelta)
    {
        if (state.Count == WindowSize)
            state.SampleSum -= samples[state.Head];
        else state.Count++;

        samples[state.Head] = rawDelta;
        state.SampleSum += rawDelta;
        state.Head = (state.Head + 1) & (WindowSize - 1);

        if (state.Head == 0 && state.Count == WindowSize)
            RecomputeSum();
    }

    private void RecomputeSum()
    {
        var sum = 0d;

        for (var i = 0; i < WindowSize; i++)
            sum += samples[i];

        state.SampleSum = sum;
    }

    private struct SnapState
    {
        internal double SampleSum;
        internal int Count;
        internal int Head;
        internal int LastTargetHz;
    }
}
