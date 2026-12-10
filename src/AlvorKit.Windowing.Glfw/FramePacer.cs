namespace AlvorKit;

/// <summary>Hybrid sleep-plus-spin frame-rate limiter delivering flat frame pacing without burning idle CPU.</summary>
internal class FramePacer : IDisposable
{
    private const double WindowsSpinMarginMs = 2.0;
    private const double FallbackSpinMarginMs = 2.5;
    private const double MinWaitableSleepMs = 0.5;
    private const uint HighResolutionTimerFlag = 0x00000002;
    private const uint TimerAllAccess = 0x001F0003;
    private const uint InfiniteWait = 0xFFFFFFFF;

    private readonly nint waitableTimer;
    private long nextDeadlineTicks;
    private int lastLimit;
    private bool disposed;

    /// <summary>Creates a frame pacer, allocating a Windows high-resolution waitable timer when supported.</summary>
    internal FramePacer()
    {
        if (OperatingSystem.IsWindows())
            waitableTimer = CreateWaitableTimerExW(0, null, HighResolutionTimerFlag, TimerAllAccess);
    }

    /// <summary>Resolves the active FPS cap for focus state (0 means uncapped).</summary>
    internal static int ResolveEffectiveLimit(bool isFocused, int maxFps, int backgroundMaxFps)
    {
        var fg = Math.Max(0, maxFps);
        var bg = Math.Max(0, backgroundMaxFps);

        if (isFocused || bg == 0)
            return fg;

        return fg > 0 ? Math.Min(fg, bg) : bg;
    }

    /// <summary>Resets accumulated frame deadlines so the next paced frame begins immediately.</summary>
    internal void Reset()
    {
        nextDeadlineTicks = 0;
        lastLimit = 0;
    }

    /// <summary>Waits until the next target frame deadline for <paramref name="targetFps"/> (no-op when &lt;= 0).</summary>
    internal void WaitForNextFrame(int targetFps)
    {
        if (targetFps <= 0)
        {
            Reset();
            return;
        }

        var now = Stopwatch.GetTimestamp();
        var periodTicks = (long)Math.Round(Stopwatch.Frequency / (double)targetFps);

        if (periodTicks <= 0)
            return;

        if (lastLimit != targetFps || nextDeadlineTicks == 0 || now - nextDeadlineTicks > periodTicks)
        {
            lastLimit = targetFps;
            nextDeadlineTicks = now + periodTicks;
            return;
        }

        var spinMarginMs = waitableTimer != 0 ? WindowsSpinMarginMs : FallbackSpinMarginMs;
        var spinMarginTicks = (long)(Stopwatch.Frequency * (spinMarginMs / 1000.0));
        var minSleepTicks = (long)(Stopwatch.Frequency * ((waitableTimer != 0 ? MinWaitableSleepMs : 1.0) / 1000.0));

        while (true)
        {
            var remaining = nextDeadlineTicks - Stopwatch.GetTimestamp();

            if (remaining <= 0)
                break;

            var sleepTicks = remaining - spinMarginTicks;

            if (sleepTicks >= minSleepTicks)
                SleepCoarse(sleepTicks);
            else Thread.SpinWait(8);
        }

        var done = Stopwatch.GetTimestamp();
        nextDeadlineTicks = done - nextDeadlineTicks > periodTicks
            ? done + periodTicks
            : nextDeadlineTicks + periodTicks;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (disposed)
            return;

        disposed = true;

        if (waitableTimer != 0)
            CloseHandle(waitableTimer);
    }

    private void SleepCoarse(long sleepTicks)
    {
        var sleepMs = sleepTicks * 1000.0 / Stopwatch.Frequency;

        if (waitableTimer != 0)
        {
            var dueTime100Ns = -(long)(sleepMs * 10_000.0);

            if (SetWaitableTimer(waitableTimer, ref dueTime100Ns, 0, 0, 0, false))
                WaitForSingleObject(waitableTimer, InfiniteWait);

            return;
        }

        var wholeMs = (int)Math.Floor(sleepMs);

        if (wholeMs >= 1)
            Thread.Sleep(wholeMs);
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern nint CreateWaitableTimerExW(nint attributes, string? name, uint flags, uint desiredAccess);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWaitableTimer(nint timer, ref long dueTime, int period, nint completion, nint arg, [MarshalAs(UnmanagedType.Bool)] bool resume);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern uint WaitForSingleObject(nint handle, uint milliseconds);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseHandle(nint handle);
}
