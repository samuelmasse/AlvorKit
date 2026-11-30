namespace AlvorKit;

[TestClass]
public sealed class RootRuntimeModelTest
{
    /// <summary>The base state lifecycle and rendering callbacks are safe no-ops.</summary>
    [TestMethod]
    public void State_DefaultCallbacks_AreNoOps()
    {
        var state = new State();

        state.Load();
        state.Update(1);
        state.Frame(2);
        state.Draw();
        state.Render();
        state.Unload();
    }

    /// <summary>The base script inherits state callbacks and defaults to order zero and full-canvas drawing.</summary>
    [TestMethod]
    public void Script_DefaultCallbacks_AreNoOps()
    {
        var script = new Script();

        script.Load();
        script.Update(1);
        script.Frame(2);
        script.Draw();
        script.Render();
        script.Unload();

        Assert.AreEqual(0, script.Order);
        Assert.IsNull(script.DrawArea);
        Assert.IsNull(script.DrawViewport);
    }

    /// <summary>Scripts can override the draw area used for two-dimensional rendering.</summary>
    [TestMethod]
    public void Script_DrawArea_CanBeOverridden()
    {
        var script = new DrawAreaScript();

        Assert.AreEqual(new Vec2(80, 45), script.DrawArea);
    }

    /// <summary>Scripts can restrict two-dimensional rendering to a physical canvas viewport.</summary>
    [TestMethod]
    public void Script_DrawViewport_CanBeOverridden()
    {
        var script = new DrawViewportScript();

        Assert.AreEqual(
            new Box2((10, 20), (90, 65)),
            script.DrawViewport);
    }

    /// <summary>A top-left canvas rectangle maps to OpenGL's bottom-left viewport coordinates.</summary>
    [TestMethod]
    public void OpenGLGraphics2DBackend_ResolveGlViewport_FlipsCanvasY()
    {
        var (origin, size) = OpenGLGraphics2DBackend.ResolveGlViewport(
            (800, 600),
            new((100, 50), (500, 250)));

        Assert.AreEqual(new Vec2i(100, 350), origin);
        Assert.AreEqual(new Vec2u(400u, 200u), size);
    }

    /// <summary>Root state unloads the previous state and loads the replacement.</summary>
    [TestMethod]
    public void RootState_Current_TransitionsStateLifecycle()
    {
        var rootState = new RootState();
        var first = new TrackingState();
        var second = new TrackingState();

        rootState.Current = first;
        rootState.Current = second;

        Assert.AreSame(second, rootState.Current);
        Assert.AreEqual(1, first.Loads);
        Assert.AreEqual(1, first.Unloads);
        Assert.AreEqual(1, second.Loads);
        Assert.AreEqual(0, second.Unloads);
    }

    /// <summary>Each root uses its own shutdown policy when handling an unhandled exception.</summary>
    [TestMethod]
    public void RootShutdown_ClosesByDefaultAndHonorsARootOverride()
    {
        var injector = new Injector();
        var defaultHost = new FakeWindowHost { ThrowOnMonitorSize = true };
        var defaultRoot = injector.Scope<RootScope>().With(new RootScreen(new WindowLoop(defaultHost)));
        var disabledHost = new FakeWindowHost();
        var disabledRoot = injector.Scope<RootScope>()
            .With(new RootScreen(new WindowLoop(disabledHost)))
            .With(new RootFailSafeConfig { Enabled = false });

        var defaultShutdown = defaultRoot.Get<RootShutdown>();
        var disabledShutdown = disabledRoot.Get<RootShutdown>();
        defaultShutdown.OnUnhandledException();
        disabledShutdown.OnUnhandledException();

        Assert.IsTrue(defaultShutdown.Started);
        Assert.IsTrue(defaultHost.IsExiting);
        Assert.IsTrue(disabledShutdown.Started);
        Assert.IsFalse(disabledHost.IsExiting);
    }

    /// <summary>The root measures its first frame from startup and freezes the interval on unload.</summary>
    [TestMethod]
    public void RootMetrics_ExposesFrameMetricAndWindow()
    {
        var metrics = new RootMetrics();

        metrics.Start();
        metrics.FrameMetric.End();
        metrics.Stop();

        Assert.AreEqual(1, metrics.Frame.Ticks);
        Assert.IsTrue(metrics.Frame.Last >= 0);
        Assert.AreEqual(metrics.Frame.Last, metrics.Frame.Average);
    }

    private sealed class TrackingState : State
    {
        internal int Loads { get; private set; }

        internal int Unloads { get; private set; }

        public override void Load() => Loads++;

        public override void Unload() => Unloads++;
    }

    private sealed class DrawAreaScript : Script
    {
        public override Vec2? DrawArea => new(80, 45);
    }

    private sealed class DrawViewportScript : Script
    {
        public override Box2? DrawViewport => new((10, 20), (90, 65));
    }
}
