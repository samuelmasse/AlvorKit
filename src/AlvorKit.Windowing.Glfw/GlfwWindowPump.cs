namespace AlvorKit;

/// <summary>Runs native GLFW polling, precision frame-rate pacing, and update/render frame dispatch.</summary>
[ExcludeFromCodeCoverage]
internal class GlfwWindowPump(Glfw glfw, GlfwWindow window) : IDisposable
{
    private readonly Stopwatch clock = new();
    private readonly FramePacer pacer = new();

    /// <summary>Runs native polling hooks and forwards timed update and render frames until close.</summary>
    internal void Run(
        Action beforePollEvents,
        Action afterPollEvents,
        Action<WindowFrameEvent> updateFrame,
        Action<WindowFrameEvent> renderFrame,
        Func<int> getTargetFps)
    {
        clock.Restart();
        pacer.Reset();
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
            var frame = new WindowFrameEvent(elapsed, now);
            updateFrame(frame);
            renderFrame(frame);
            pacer.WaitForNextFrame(getTargetFps());
        }
    }

    /// <inheritdoc />
    public void Dispose() => pacer.Dispose();
}
