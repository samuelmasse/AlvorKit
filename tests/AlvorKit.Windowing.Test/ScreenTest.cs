namespace AlvorKit;

[TestClass]
public class ScreenTest
{
    /// <summary>Focus follows the host, and maximizing leaves fullscreen with the correct restoration state.</summary>
    [TestMethod]
    public void Screen_TracksFocusAndMaximizesFromFullscreen()
    {
        var (host, loop) = WindowingTestFactory.Create();
        var screen = new WindowScreen(loop);

        host.IsFocused = true;
        Assert.IsTrue(screen.IsFocused);
        host.IsFocused = false;
        Assert.IsFalse(screen.IsFocused);

        screen.Maximize();
        Assert.AreEqual(WindowState.Maximized, host.WindowState);
        screen.IsFullscreen = true;
        screen.Maximize();
        Assert.IsFalse(screen.IsFullscreen);
        Assert.AreEqual(WindowState.Maximized, host.WindowState);

        screen.IsFullscreen = true;
        screen.IsFullscreen = false;
        Assert.AreEqual(WindowState.Maximized, host.WindowState);
    }

    [TestMethod]
    public void Screen_IsExiting_HasCorrectValue()
    {
        var (host, loop) = WindowingTestFactory.Create();
        var screen = new WindowScreen(loop);

        Assert.IsFalse(screen.IsExiting);

        host.IsExiting = true;

        Assert.IsTrue(screen.IsExiting);
    }

    [TestMethod]
    public void Screen_HasDecorationProps()
    {
        var (host, loop) = WindowingTestFactory.Create();
        var screen = new WindowScreen(loop)
        {
            IsVisible = true,
            Title = "Windowing test",
            Size = new(640, 480)
        };
        screen.Close();

        Assert.IsTrue(screen.IsVisible);
        Assert.AreEqual("Windowing test", screen.Title);
        Assert.IsTrue(host.IsVisible);
        Assert.AreEqual("Windowing test", host.Title);
        Assert.AreEqual(new Vec2u(640u, 480u), host.ClientSize);
        Assert.AreEqual(1, host.CloseCount);
    }

    [TestMethod]
    public void Screen_SetIcon_ForwardsToHost()
    {
        var (host, loop) = WindowingTestFactory.Create();
        var screen = new WindowScreen(loop);
        Vec4u8[] pixels =
        [
            (0xAB, 0x01, 0x02, 0x03),
            (0x04, 0x05, 0x06, 0x07),
            (0x08, 0x09, 0x0A, 0x0B),
            (0x0C, 0x0D, 0x0E, 0xCD)
        ];

        screen.SetIcon((2, 2), pixels);

        Assert.AreEqual(1, host.SetIconCount);
        Assert.AreEqual(new Vec2u(2u, 2u), host.LastIconSize);
        CollectionAssert.AreEqual(pixels, host.LastIconPixels);
    }

    /// <summary>Multi-resolution window icons forward every candidate image to the host.</summary>
    [TestMethod]
    public void Screen_SetIcons_ForwardsToHost()
    {
        var (host, loop) = WindowingTestFactory.Create();
        var screen = new WindowScreen(loop);
        WindowIconImage[] icons =
        [
            new((1, 1), new Vec4u8[] { (1, 2, 3, 255) }),
            new((2, 2), new Vec4u8[] { (4, 5, 6, 255), (7, 8, 9, 255), (10, 11, 12, 255), (13, 14, 15, 255) }),
        ];

        screen.SetIcons(icons);

        Assert.AreEqual(1, host.SetIconCount);
        Assert.HasCount(2, host.LastIcons);
        Assert.AreEqual(new Vec2u(1u, 1u), host.LastIcons[0].Size);
        Assert.AreEqual(new Vec2u(2u, 2u), host.LastIcons[1].Size);
    }

    [TestMethod]
    public void Screen_Size_UpdatesCanvasImmediately()
    {
        var (_, loop) = WindowingTestFactory.Create();
        var screen = new WindowScreen(loop);
        var canvas = new WindowCanvas(loop);

        screen.Size = new(640, 480);

        Assert.AreEqual(new Vec2u(640u, 480u), canvas.Size);
    }

    [TestMethod]
    public void Screen_MonitorProps_AreForwarded()
    {
        var (host, loop) = WindowingTestFactory.Create();
        var screen = new WindowScreen(loop);
        host.MonitorSize = new(2560, 1440);
        host.MonitorScale = 1.5f;

        Assert.AreEqual(new Vec2u(2560u, 1440u), screen.MonitorSize);
        Assert.AreEqual(1.5f, screen.MonitorScale);
    }

    [TestMethod]
    public void Screen_Fullscreen_CanToggle()
    {
        var (host, loop) = WindowingTestFactory.Create();
        var screen = new WindowScreen(loop)
        {
            IsFullscreen = false
        };
        screen.ToggleFullscreen();

        Assert.IsTrue(screen.IsFullscreen);
        Assert.AreEqual(WindowState.Fullscreen, host.WindowState);

        screen.IsFullscreen = true;
        screen.ToggleFullscreen();

        Assert.IsFalse(screen.IsFullscreen);
        Assert.AreEqual(WindowState.Normal, host.WindowState);
    }

    [TestMethod]
    public void Screen_Fullscreen_SetterIgnoresMatchingState()
    {
        var (host, loop) = WindowingTestFactory.Create();
        var screen = new WindowScreen(loop);
        host.WindowState = WindowState.Fullscreen;

        screen.IsFullscreen = true;

        Assert.AreEqual(WindowState.Fullscreen, host.WindowState);
    }

    [TestMethod]
    public void Screen_Fullscreen_FromMaximized_RestoresPreviousState()
    {
        var (host, loop) = WindowingTestFactory.Create();
        var screen = new WindowScreen(loop);
        host.WindowState = WindowState.Maximized;

        screen.ToggleFullscreen();
        screen.ToggleFullscreen();

        Assert.AreEqual(WindowState.Maximized, host.WindowState);
    }

    [TestMethod]
    public void Screen_VSync_CanToggle()
    {
        var (host, loop) = WindowingTestFactory.Create();
        var screen = new WindowScreen(loop)
        {
            IsVSyncEnabled = false
        };
        screen.ToggleVSync();

        Assert.IsTrue(screen.IsVSyncEnabled);
        Assert.IsTrue(host.IsVSyncEnabled);

        screen.IsVSyncEnabled = true;
        screen.ToggleVSync();

        Assert.IsFalse(screen.IsVSyncEnabled);
        Assert.IsFalse(host.IsVSyncEnabled);
    }

    [TestMethod]
    public void Screen_VSync_SetterIgnoresMatchingState()
    {
        var (host, loop) = WindowingTestFactory.Create();
        var screen = new WindowScreen(loop);
        host.IsVSyncEnabled = true;

        screen.IsVSyncEnabled = true;

        Assert.IsTrue(host.IsVSyncEnabled);
    }
}
