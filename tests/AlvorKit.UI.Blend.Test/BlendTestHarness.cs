namespace AlvorKit;

/// <summary>Runs real Blend composition and UI phases over embedded Inter fonts, scripted input, and recording GL.</summary>
internal class BlendTestHarness : IDisposable
{
    private readonly FakeWindowHost host = new();
    private readonly BlendRecordingGl backend = new();
    private readonly TestGraphicsSession session;
    private readonly RootScope root;
    private readonly AppBlendUi bl;
    private readonly RootUiScript script;
    private readonly RootInputActions actions;
    private readonly RootGraphics2D graphics;

    internal FakeWindowHost Host => host;
    internal BlendRecordingGl Backend => backend;
    internal RootScope Root => root;
    internal RootInputActions Actions => actions;
    internal IGraphics2DBackend Graphics2D => session.Graphics2D;
    internal AppBlendUi Blend => bl;
    internal UiRoot Ui => root.Get<RootUi>().Default.Root;

    internal BlendTestHarness() : this(BlendPalette.Default, new BlendMetrics()) { }

    internal BlendTestHarness(BlendPalette palette, BlendMetrics metrics)
    {
        var window = new WindowLoop(host);
        var gl = new RootGl(backend);
        var graphics2D = new OpenGLGraphics2DBackend(gl);
        session = new(gl, graphics2D);
        var injector = new Injector();
        injector.Add(window);
        injector.Add<Ft>(new FtBackend());
        injector.Add<IGraphicsSession>(session);
        injector.Add<IGraphics2DBackend>(graphics2D);
        actions = new(window);
        root = injector.Scope<RootScope>()
            .With(gl)
            .With(new RootCanvas(window))
            .With(new RootScreen(window))
            .With(new RootKeyboard(window))
            .With(new RootMouse(window))
            .With(new RootInput(window))
            .With(actions)
            .With(new RootSprites(new SpriteBatch(graphics2D)));
        root.Add(new RootFiles(root.Get<RootFs>(), []));
        new UiSetup().Apply(root);
        var app = root.Scope<AppScope>().With(palette).With(metrics);
        bl = app.Get<AppBlendUi>();
        script = root.Get<RootUiScript>();
        graphics = root.Get<RootGraphics2D>();
        window.Update += OnUpdate;
        host.MousePosition = (790, 590);
        host.RaiseMouseMove(host.MousePosition);
    }

    internal void Tick() => host.RaiseUpdate(0.016);
    internal void Draw() => graphics.Render();

    private void OnUpdate(double delta)
    {
        actions.Update(delta);
        script.Update(delta);
    }

    internal void Press(Keys key)
    {
        host.RaiseKeyDown(key);
        Tick();
        host.RaiseKeyUp(key);
        Tick();
    }

    public void Dispose()
    {
        bl.Dispose();
        script.Unload();
        root.Get<RootUnload>().Run();
        graphics.Unload();
        session.Dispose();
    }

    [AttributeUsage(AttributeTargets.Class, Inherited = false)]
    private class AppAttribute : InjectorAttribute;

    [App]
    private class AppScope : InjectorScope<AppAttribute>;

    [App]
    internal class AppBlendUi(RootUi ui, RootInter fonts, IGraphics2DBackend graphics, BlendPalette palette, BlendMetrics metrics)
        : BlendUi(ui, fonts, graphics, palette, metrics);

    private class TestGraphicsSession(RootGl gl, OpenGLGraphics2DBackend graphics2D) : IGraphicsSession
    {
        private bool disposed;

        public IGraphics2DBackend Graphics2D => graphics2D;
        public ProjectionDepthRange DepthRange => ProjectionDepthRange.NegativeOneToOne;
        public TextureOrigin RenderTargetOrigin => TextureOrigin.BottomLeft;

        public void Clear(Vec4 color) { }
        public void OnFrame() { }
        public bool BeginFrame(Vec2u canvasSize) => canvasSize.X > 0 && canvasSize.Y > 0;
        public void Present() { }
        public void SetVSyncMode(VSyncMode mode) { }
        public byte[] CaptureRgba(Vec2u size) => new byte[(int)(size.X * size.Y * 4)];

        public void Dispose()
        {
            if (disposed)
                return;

            disposed = true;
            graphics2D.Dispose();
            gl.Dispose();
        }
    }
}
