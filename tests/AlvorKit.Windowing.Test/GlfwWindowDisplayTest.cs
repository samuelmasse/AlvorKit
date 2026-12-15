namespace AlvorKit;

[TestClass]
public class GlfwWindowDisplayTest
{
    /// <summary>A drawable size request must round-trip on a Retina framebuffer rather than doubling on every launch.</summary>
    [TestMethod]
    public void DrawableSize_Retina_RoundTrips()
    {
        var glfw = new WindowingTestGlfw(new(960, 540)) { FramebufferSize = new(1920, 1080) };
        using var host = new GlfwWindowHost(glfw, glfw.Window);
        host.ClientSize = new(2560, 1600);

        Assert.AreEqual(new Vec2u(1280, 800), glfw.WindowSize);
        Assert.AreEqual(new Vec2u(2560, 1600), host.ClientSize);
        host.ClientSize = host.ClientSize;
        Assert.AreEqual(new Vec2u(2560, 1600), host.ClientSize);
    }

    /// <summary>DPI follows the window as it moves to another display without restarting the game.</summary>
    [TestMethod]
    public void MonitorScale_TracksWindowDpi()
    {
        var glfw = new WindowingTestGlfw(new(960, 540)) { ContentScale = new(1.25f, 1.25f) };
        using var host = new GlfwWindowHost(glfw, glfw.Window);
        Assert.AreEqual(1.25f, host.MonitorScale);
        glfw.ContentScale = new(2, 2);
        Assert.AreEqual(2f, host.MonitorScale);
    }

    /// <summary>Borderless fullscreen covers the current monitor without an exclusive mode switch and restores bounds on exit.</summary>
    [TestMethod]
    public void Fullscreen_UsesCurrentMonitorAndRestoresWindow()
    {
        var glfw = new WindowingTestGlfw(new(1280, 800)) { WindowPosition = new(2200, 100) };
        using var host = new GlfwWindowHost(glfw, glfw.Window);
        var loop = new WindowLoop(host);
        var screen = new WindowScreen(loop);
        var observedFullscreen = false;
        var observedHostFullscreen = false;
        host.Resize += _ =>
        {
            observedFullscreen = screen.IsFullscreen;
            observedHostFullscreen = host.IsFullscreen;
        };
        screen.ToggleFullscreen();

        Assert.IsTrue(host.IsFullscreen);
        Assert.IsFalse(glfw.Decorated);
        Assert.AreEqual(default, glfw.GetWindowMonitor(glfw.Window));
        Assert.AreEqual(new Vec2i(1920, 0), glfw.WindowPosition);
        Assert.AreEqual(new Vec2u(3840, 2160), host.ClientSize);
        Assert.AreEqual(1, host.MonitorIndex);
        Assert.IsTrue(observedFullscreen);
        Assert.IsTrue(observedHostFullscreen);

        screen.ToggleFullscreen();

        Assert.IsFalse(host.IsFullscreen);
        Assert.IsTrue(glfw.Decorated);
        Assert.AreEqual(new Vec2u(1280, 800), host.ClientSize);
        Assert.AreEqual(new Vec2i(2200, 100), glfw.WindowPosition);
        Assert.IsFalse(observedFullscreen);
        Assert.IsFalse(observedHostFullscreen);
    }

    /// <summary>Straddling windows use greatest overlap; windows outside all displays use the nearest monitor.</summary>
    [TestMethod]
    [DataRow(1700, 0, 1, 1920, 3840, 2160)]
    [DataRow(-1800, 0, 0, 0, 1920, 1080)]
    [DataRow(6000, 0, 1, 1920, 3840, 2160)]
    public void Fullscreen_SelectsOverlapOrNearestMonitor(int x, int y, int expectedMonitorIndex, int expectedX, int expectedW, int expectedH)
    {
        var glfw = new WindowingTestGlfw(new(800, 600)) { WindowPosition = new(x, y) };
        using var host = new GlfwWindowHost(glfw, glfw.Window);
        host.WindowState = WindowState.Fullscreen;
        Assert.IsFalse(glfw.Decorated);
        Assert.AreEqual(expectedMonitorIndex, host.MonitorIndex);
        Assert.AreEqual(new Vec2i(expectedX, 0), glfw.WindowPosition);
        Assert.AreEqual(new Vec2u((uint)expectedW, (uint)expectedH), host.ClientSize);
    }

    /// <summary>Changing MonitorIndex relocates both windowed and borderless fullscreen windows to the target display.</summary>
    [TestMethod]
    public void MonitorIndex_RelocatesWindowAndBorderlessFullscreen()
    {
        var glfw = new WindowingTestGlfw(new(1280, 720)) { WindowPosition = new(100, 100) };
        using var host = new GlfwWindowHost(glfw, glfw.Window);
        var monitors = new List<MonitorInfo>();
        host.GetMonitors(monitors);

        Assert.AreEqual(2, monitors.Count);
        Assert.AreEqual(0, host.MonitorIndex);

        host.MonitorIndex = 1;
        Assert.AreEqual(1, host.MonitorIndex);
        Assert.IsTrue(glfw.WindowPosition.X >= 1920);

        host.WindowState = WindowState.Fullscreen;
        Assert.AreEqual(new Vec2u(3840, 2160), host.ClientSize);

        host.MonitorIndex = 0;
        Assert.AreEqual(0, host.MonitorIndex);
        Assert.AreEqual(Vec2i.Zero, glfw.WindowPosition);
        Assert.AreEqual(new Vec2u(1920, 1080), host.ClientSize);
        Assert.IsFalse(glfw.Decorated);
    }

    /// <summary>Caches monitor placement across repeated reads and invalidates when moved, resized, or maximized.</summary>
    [TestMethod]
    public void MonitorIndex_CachesAcrossReadsAndInvalidatesOnWindowChanges()
    {
        var glfw = new WindowingTestGlfw(new(1280, 720)) { WindowPosition = new(100, 100) };
        using var host = new GlfwWindowHost(glfw, glfw.Window);

        Assert.AreEqual(0, host.MonitorIndex);
        var monitorsAfterFirst = glfw.GetMonitorsCalls;
        var modesAfterFirst = glfw.GetVideoModeCalls;

        Assert.AreEqual(0, host.MonitorIndex);
        Assert.AreEqual(0, host.MonitorIndex);
        Assert.AreEqual(monitorsAfterFirst, glfw.GetMonitorsCalls);
        Assert.AreEqual(modesAfterFirst, glfw.GetVideoModeCalls);

        glfw.RaiseWindowPos(new(2200, 100));
        Assert.AreEqual(1, host.MonitorIndex);
        Assert.IsTrue(glfw.GetMonitorsCalls > monitorsAfterFirst);
        var monitorsAfterMove = glfw.GetMonitorsCalls;

        Assert.AreEqual(1, host.MonitorIndex);
        Assert.AreEqual(monitorsAfterMove, glfw.GetMonitorsCalls);

        glfw.WindowPosition = new(100, 100);
        glfw.RaiseMaximize(true);
        Assert.AreEqual(0, host.MonitorIndex);
        Assert.IsTrue(glfw.GetMonitorsCalls > monitorsAfterMove);
    }

    /// <summary>FramePacer applies the tighter background limit when unfocused and returns foreground cap when focused.</summary>
    [TestMethod]
    public void FramePacer_ResolveEffectiveLimit_RespectsFocusAndCaps()
    {
        Assert.AreEqual(0, FramePacer.ResolveEffectiveLimit(true, 0, 30));
        Assert.AreEqual(144, FramePacer.ResolveEffectiveLimit(true, 144, 30));
        Assert.AreEqual(30, FramePacer.ResolveEffectiveLimit(false, 0, 30));
        Assert.AreEqual(30, FramePacer.ResolveEffectiveLimit(false, 144, 30));
        Assert.AreEqual(15, FramePacer.ResolveEffectiveLimit(false, 15, 30));
        Assert.AreEqual(144, FramePacer.ResolveEffectiveLimit(false, 144, 0));
    }

    /// <summary>FramePacer paces high-refresh 240 FPS loops cleanly without falling into coarse 15 ms OS sleep stalls.</summary>
    [TestMethod]
    public void FramePacer_WaitForNextFrame_240FpsHasNoCoarseSleepStalls()
    {
        using var pacer = new FramePacer();
        pacer.WaitForNextFrame(240);

        var maxIntervalMs = 0.0;
        var prev = System.Diagnostics.Stopwatch.GetTimestamp();

        for (var i = 0; i < 30; i++)
        {
            pacer.WaitForNextFrame(240);
            var now = System.Diagnostics.Stopwatch.GetTimestamp();
            var ms = (now - prev) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
            prev = now;

            if (ms > maxIntervalMs)
                maxIntervalMs = ms;
        }

        Assert.IsTrue(maxIntervalMs < 10.0, $"Expected smooth ~4.17ms pacing without 15ms sleep stalls, saw max {maxIntervalMs:F2}ms.");
    }
}
