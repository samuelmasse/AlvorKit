namespace AlvorKit;

/// <summary>Runs native GLFW polling, precision frame-rate pacing, and update/render frame dispatch.</summary>
[ExcludeFromCodeCoverage]
internal class GlfwWindowPump(Glfw glfw, GlfwWindow window) : IDisposable
{
    private readonly Stopwatch clock = new();
    private readonly FramePacer pacer = new();
    private readonly VSyncDeltaSnapper deltaSnapper = new();

    /// <summary>Runs native polling hooks and forwards timed update and render frames until close.</summary>
    internal void Run(
        Action beforePollEvents,
        Action afterPollEvents,
        Action<WindowFrameEvent> updateFrame,
        Action<WindowFrameEvent> renderFrame,
        Func<double, FramePacingTarget> getPacingTarget)
    {
        clock.Restart();
        pacer.Reset();
        deltaSnapper.Reset();
        var previous = clock.Elapsed.TotalSeconds;

        while (!glfw.WindowShouldClose(window))
        {
            beforePollEvents();
            try
            {
                glfw.PollEvents();
            }
            finally
            {
                afterPollEvents();
            }

            var now = clock.Elapsed.TotalSeconds;
            var elapsed = now - previous;
            previous = now;
            var target = getPacingTarget(now);
            var updateElapsed = deltaSnapper.Smooth(elapsed, target.VSyncEnabled, target.SnapTargetHz);
            updateFrame(new(updateElapsed, now));
            renderFrame(new(elapsed, now));
            pacer.WaitForNextFrame(target.LimitFps);
        }
    }

    /// <inheritdoc />
    public void Dispose() => pacer.Dispose();
}

/// <summary>Active frame-rate limiter and VSync delta-snapping parameters resolved for the current frame.</summary>
internal readonly record struct FramePacingTarget(int LimitFps, bool VSyncEnabled, int SnapTargetHz)
{
    /// <summary>Resolves frame-rate cap and VSync delta-snapping rate from focus, VSync mode, and cached monitor refresh.</summary>
    internal static FramePacingTarget Resolve(
        bool isFocused,
        int maxFps,
        int backgroundMaxFps,
        VSyncMode vsyncMode,
        GlfwWindowMode mode,
        double nowSeconds)
    {
        var limitFps = FramePacer.ResolveEffectiveLimit(isFocused, maxFps, backgroundMaxFps);

        if (vsyncMode != VSyncMode.On)
            return new(limitFps, false, 0);

        var refreshHz = mode.GetCachedRefreshRate(nowSeconds);
        var snapHz = refreshHz > 0 && limitFps > 0 ? Math.Min(refreshHz, limitFps) : refreshHz;
        return new(limitFps, true, snapHz);
    }
}
