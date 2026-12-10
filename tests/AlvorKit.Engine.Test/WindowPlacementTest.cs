namespace AlvorKit;

[TestClass]
public class WindowPlacementTest
{
    /// <summary>Default centering places the outer window frame symmetrically inside an offset monitor work area.</summary>
    [TestMethod]
    public void CenterDefault_WithFrameAndOffsetWorkarea_CentersOuterFrame()
    {
        var frame = new WindowFrameInsets(8, 31, 8, 8);
        var centered = WindowPlacementMath.CenterDefault((-1920, 40), (1920, 1040), frame);

        Assert.AreEqual(new Vec2i(1440, 780), centered.ClientSize);
        var outerX = centered.ClientPosition.X - frame.Left;
        var outerY = centered.ClientPosition.Y - frame.Top;
        var outerW = centered.ClientSize.X + frame.Horizontal;
        var outerH = centered.ClientSize.Y + frame.Vertical;
        Assert.AreEqual(-1920 + ((1920 - outerW) / 2), outerX);
        Assert.AreEqual(40 + ((1040 - outerH) / 2), outerY);
    }

    /// <summary>Capturing and resolving normal bounds on the same display restores the exact client pixels.</summary>
    [TestMethod]
    public void CaptureAndResolveNormal_SameResolution_RoundTripsExactPixels()
    {
        var monitor = new WindowMonitorArea("Main", 0, (0, 0), (2560, 1400));
        var frame = new WindowFrameInsets(8, 31, 8, 8);
        var original = new WindowBounds((320, 180), (1280, 720));

        var placement = WindowPlacementMath.CaptureNormal(original, frame, monitor);
        var restored = WindowPlacementMath.ResolveNormalBounds(placement, monitor, frame);

        Assert.AreEqual(original, restored);
    }

    /// <summary>Restoring proportional bounds onto a smaller display scales cleanly and enforces minimum client size.</summary>
    [TestMethod]
    public void ResolveNormalBounds_SmallerDisplay_ScalesAndClampsMinimum()
    {
        var largeMonitor = new WindowMonitorArea("4K", 0, (0, 0), (3840, 2100));
        var smallMonitor = new WindowMonitorArea("Laptop", 0, (0, 0), (1280, 720));
        var frame = new WindowFrameInsets(8, 30, 8, 8);
        var original = new WindowBounds((488, 290), (2864, 1532));

        var saved = WindowPlacementMath.CaptureNormal(original, frame, largeMonitor);
        var scaled = WindowPlacementMath.ResolveNormalBounds(saved, smallMonitor, frame);

        Assert.IsTrue(scaled.ClientSize.X <= smallMonitor.WorkSize.X - frame.Horizontal);
        Assert.IsTrue(scaled.ClientSize.Y <= smallMonitor.WorkSize.Y - frame.Vertical);
        Assert.AreEqual(944, scaled.ClientSize.X);
        Assert.AreEqual(500, scaled.ClientSize.Y);

        var tiny = new WindowPlacement(WindowState.Normal, "Laptop", 0, (0.95f, 0.95f), (0.05f, 0.05f));
        var clamped = WindowPlacementMath.ResolveNormalBounds(tiny, smallMonitor, frame);

        Assert.AreEqual(WindowPlacementMath.MinimumClientWidth, clamped.ClientSize.X);
        Assert.AreEqual(WindowPlacementMath.MinimumClientHeight, clamped.ClientSize.Y);
        Assert.IsTrue(clamped.ClientPosition.X - frame.Left >= 0);
        Assert.IsTrue(clamped.ClientPosition.Y - frame.Top >= 0);
        Assert.IsTrue(clamped.ClientPosition.X + clamped.ClientSize.X + frame.Right <= smallMonitor.WorkSize.X);
        Assert.IsTrue(clamped.ClientPosition.Y + clamped.ClientSize.Y + frame.Bottom <= smallMonitor.WorkSize.Y);
    }

    /// <summary>Maximized and fullscreen TOML files omit proportional bounds and reject minimized or malformed input.</summary>
    [TestMethod]
    public void Store_SerializesModeOnlyWithoutFractions_AndValidatesInput()
    {
        var fullscreen = new WindowPlacement(WindowState.Fullscreen, "DELL U2723QE", 1, null, null);
        var toml = WindowPlacementStore.Serialize(fullscreen);

        Assert.IsFalse(toml.Contains("Width", StringComparison.Ordinal));
        Assert.IsFalse(toml.Contains("Height", StringComparison.Ordinal));
        Assert.IsFalse(toml.Contains("X =", StringComparison.Ordinal));
        Assert.IsTrue(WindowPlacementStore.TryParse(toml, out var parsed));
        Assert.AreEqual(WindowState.Fullscreen, parsed.Mode);
        Assert.AreEqual("DELL U2723QE", parsed.Monitor);
        Assert.AreEqual(1, parsed.MonitorIndex);
        Assert.IsNull(parsed.Position);
        Assert.IsNull(parsed.Size);

        Assert.IsFalse(WindowPlacementStore.TryParse("Mode = \"Minimized\"", out _));
        Assert.IsFalse(WindowPlacementStore.TryParse("Mode = \"Normal\"\nX = 0.1\nY = 0.1\nWidth = 0\nHeight = 0.5", out _));
        Assert.IsFalse(WindowPlacementStore.TryParse("not valid toml === [", out _));
    }

    /// <summary>Monitor resolution distinguishes identical names by index, falls back to name match, then to primary.</summary>
    [TestMethod]
    public void ResolveMonitor_UsesIndexAndNameThenPrimaryFallback()
    {
        WindowMonitorArea[] monitors =
        [
            new("DELL U2723QE", 0, (0, 0), (1920, 1040)),
            new("DELL U2723QE", 1, (1920, 0), (2560, 1400)),
            new("LG OLED", 2, (4480, 0), (3840, 2100)),
        ];

        Assert.AreEqual(1, WindowPlacementMath.ResolveMonitor(monitors, 0, "DELL U2723QE", 1).Index);
        Assert.AreEqual(2, WindowPlacementMath.ResolveMonitor(monitors, 0, "LG OLED", 9).Index);
        Assert.AreEqual(0, WindowPlacementMath.ResolveMonitor(monitors, 0, "Disconnected", 5).Index);
    }

    /// <summary>Tracker saves normal placement on unload and restores the exact client bounds on the next session.</summary>
    [TestMethod]
    public void Tracker_NormalBounds_PersistsAndRestoresAcrossSessions()
    {
        using var workspace = TempWorkspace.Create("WindowPlacement");
        using var logs = new LogRuntime(TextWriter.Null);
        var file = workspace.PathFor("window.toml");
        WindowMonitorArea[] monitors = [new("Primary", 0, (0, 0), (1920, 1040))];
        var frame = new WindowFrameInsets(8, 31, 8, 8);
        var glfw1 = new WindowPlacementTestGlfw(monitors, frame, (200, 120), (1200, 700));

        try
        {
            using var host1 = new GlfwWindowHost(glfw1, glfw1.Window);
            var screen1 = new WindowScreen(new(host1));
            var tracker1 = new WindowPlacementTracker(glfw1, glfw1.Window, host1, screen1, logs.Log, file);
            tracker1.Restore();
            tracker1.Attach();
            glfw1.WindowPosition = (410, 215);
            glfw1.WindowSize = (1000, 620);
            tracker1.Save();
        }
        finally
        {
            glfw1.FreeNames();
        }

        var glfw2 = new WindowPlacementTestGlfw(monitors, frame, (0, 0), (1440, 780));

        try
        {
            using var host2 = new GlfwWindowHost(glfw2, glfw2.Window);
            var screen2 = new WindowScreen(new(host2));
            var tracker2 = new WindowPlacementTracker(glfw2, glfw2.Window, host2, screen2, logs.Log, file);
            tracker2.Restore();

            Assert.AreEqual(new Vec2i(410, 215), glfw2.WindowPosition);
            Assert.AreEqual(new Vec2i(1000, 620), glfw2.WindowSize);
            Assert.AreEqual(WindowState.Normal, host2.WindowState);
        }
        finally
        {
            glfw2.FreeNames();
        }
    }

    /// <summary>Fullscreen restore centers default bounds on the saved monitor before entering fullscreen without saving fractions.</summary>
    [TestMethod]
    public void Tracker_FullscreenOnSecondMonitor_RestoresOnTargetMonitorWithoutFractions()
    {
        using var workspace = TempWorkspace.Create("WindowPlacement");
        using var logs = new LogRuntime(TextWriter.Null);
        var file = workspace.PathFor("window.toml");
        WindowMonitorArea[] monitors =
        [
            new("Primary", 0, (0, 0), (1920, 1040)),
            new("Secondary", 1, (1920, 0), (2560, 1400)),
        ];
        var frame = new WindowFrameInsets(8, 31, 8, 8);
        var glfw1 = new WindowPlacementTestGlfw(monitors, frame, (2100, 100), (1280, 720));

        try
        {
            using var host1 = new GlfwWindowHost(glfw1, glfw1.Window);
            var screen1 = new WindowScreen(new(host1));
            var tracker1 = new WindowPlacementTracker(glfw1, glfw1.Window, host1, screen1, logs.Log, file);
            tracker1.Restore();
            tracker1.Attach();
            screen1.IsFullscreen = true;
            tracker1.Save();

            var toml = File.ReadAllText(file);
            Assert.IsTrue(toml.Contains("Mode = \"Fullscreen\"", StringComparison.Ordinal));
            Assert.IsFalse(toml.Contains("Width", StringComparison.Ordinal));
        }
        finally
        {
            glfw1.FreeNames();
        }

        var glfw2 = new WindowPlacementTestGlfw(monitors, frame, (100, 100), (1440, 780));

        try
        {
            using var host2 = new GlfwWindowHost(glfw2, glfw2.Window);
            var screen2 = new WindowScreen(new(host2));
            var tracker2 = new WindowPlacementTracker(glfw2, glfw2.Window, host2, screen2, logs.Log, file);
            tracker2.Restore();

            Assert.IsTrue(host2.IsFullscreen);
            Assert.AreEqual(new GlfwMonitor((nint)11), glfw2.AttachedMonitor);
            Assert.AreEqual(new Vec2i(2560, 1400), glfw2.WindowSize);

            screen2.ToggleFullscreen();
            Assert.IsFalse(host2.IsFullscreen);
            Assert.AreEqual(new Vec2i(1920, 1050), glfw2.WindowSize);
        }
        finally
        {
            glfw2.FreeNames();
        }
    }

    /// <summary>Closing while minimized preserves the previous non-minimized mode rather than persisting Minimized.</summary>
    [TestMethod]
    public void Tracker_MinimizedOnExit_SavesPreviousNonMinimizedMode()
    {
        using var workspace = TempWorkspace.Create("WindowPlacement");
        using var logs = new LogRuntime(TextWriter.Null);
        var file = workspace.PathFor("window.toml");
        WindowMonitorArea[] monitors = [new("Primary", 0, (0, 0), (1920, 1040))];
        var frame = new WindowFrameInsets(8, 31, 8, 8);
        var glfw = new WindowPlacementTestGlfw(monitors, frame, (200, 120), (1200, 700));

        try
        {
            using var host = new GlfwWindowHost(glfw, glfw.Window);
            var screen = new WindowScreen(new(host));
            var tracker = new WindowPlacementTracker(glfw, glfw.Window, host, screen, logs.Log, file);
            tracker.Restore();
            tracker.Attach();
            screen.Maximize();
            host.WindowState = WindowState.Minimized;
            tracker.Save();

            Assert.IsTrue(WindowPlacementStore.TryParse(File.ReadAllText(file), out var saved));
            Assert.AreEqual(WindowState.Maximized, saved.Mode);
            Assert.IsNull(saved.Position);
            Assert.IsNull(saved.Size);
        }
        finally
        {
            glfw.FreeNames();
        }
    }

    /// <summary>Invalid placement files leave the initial window bounds untouched rather than throwing at startup.</summary>
    [TestMethod]
    public void Tracker_CorruptFile_PreservesInitialBounds()
    {
        using var workspace = TempWorkspace.Create("WindowPlacement");
        using var logs = new LogRuntime(TextWriter.Null);
        var file = workspace.WriteFile("window.toml", "Mode = \"Broken\"\n");
        WindowMonitorArea[] monitors = [new("Primary", 0, (0, 0), (1920, 1040))];
        var glfw = new WindowPlacementTestGlfw(monitors, new(8, 31, 8, 8), (240, 130), (1440, 780));

        try
        {
            using var host = new GlfwWindowHost(glfw, glfw.Window);
            var screen = new WindowScreen(new(host));
            var tracker = new WindowPlacementTracker(glfw, glfw.Window, host, screen, logs.Log, file);
            tracker.Restore();

            Assert.AreEqual(new Vec2i(240, 130), glfw.WindowPosition);
            Assert.AreEqual(new Vec2i(1440, 780), glfw.WindowSize);
        }
        finally
        {
            glfw.FreeNames();
        }
    }

    /// <summary>Setup rejects blank file paths and wires restore/save cleanly through a root scope.</summary>
    [TestMethod]
    public void Setup_ValidatesPathAndPersistsThroughRootUnload()
    {
        Assert.ThrowsExactly<ArgumentException>(() => new WindowPlacementSetup("   "));

        using var workspace = TempWorkspace.Create("WindowPlacement");
        using var logs = new LogRuntime(TextWriter.Null);
        var file = workspace.PathFor("sub", "window.toml");
        WindowMonitorArea[] monitors = [new("Primary", 0, (0, 0), (1920, 1040))];
        var glfw = new WindowPlacementTestGlfw(monitors, new(0, 0, 0, 0), (160, 100), (1280, 720));

        try
        {
            using var host = new GlfwWindowHost(glfw, glfw.Window);
            var loop = new WindowLoop(host);
            var root = new Injector().Scope<RootScope>();
            root.Add(logs.Log);
            root.Add<Glfw>(glfw);
            root.Add(glfw.Window);
            root.Add<IWindowHost>(host);
            root.Add(new RootScreen(loop));

            new WindowPlacementSetup(file).Apply(root);
            root.Get<RootUnload>().Run();

            Assert.IsTrue(File.Exists(file));
            Assert.IsTrue(WindowPlacementStore.TryParse(File.ReadAllText(file), out var saved));
            Assert.AreEqual(WindowState.Normal, saved.Mode);
        }
        finally
        {
            glfw.FreeNames();
        }
    }
}
