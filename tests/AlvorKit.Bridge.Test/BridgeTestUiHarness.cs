namespace AlvorKit;

/// <summary>Headless zero-GPU <see cref="UiRuntime"/> and deterministic bitmap-font harness for UI audit tests.</summary>
internal class BridgeTestUiHarness : IDisposable
{
    private readonly FakeHost windowHost;
    private readonly FakeGraphics graphics;
    private readonly SpriteBatch batch;
    private readonly WindowLoop window;
    private readonly InputActions actions;
    private readonly UiRuntime runtime;
    private readonly Font font;
    private readonly Texture2D texture;

    /// <summary>Gets the active headless <see cref="UiRuntime"/>.</summary>
    internal UiRuntime Runtime => runtime;

    /// <summary>Gets the default surface root Ent.</summary>
    internal UiRoot Root => runtime.Default.Root;

    /// <summary>Gets the deterministic ASCII bitmap font (10px advance, 16px height at size 16).</summary>
    internal Font Font => font;

    /// <summary>Gets a dummy 16x16 texture for textured drawable tests.</summary>
    internal Texture2D Texture => texture;

    /// <summary>Creates a headless UI harness sized to 1280x720 at scale 1.0.</summary>
    internal BridgeTestUiHarness()
    {
        windowHost = new();
        graphics = new();
        window = new(windowHost);
        var mouse = new Mouse(window);
        var keyboard = new Keyboard(window);
        var windowInput = new WindowInput(window);
        actions = new(window);
        batch = new(graphics);
        runtime = new(new WindowCanvas(window), keyboard, mouse, windowInput, actions, batch.Writer, 1f);
        texture = new(graphics, (16u, 16u));
        font = CreateAsciiFont(graphics);
        window.Update += OnUpdate;
    }

    /// <summary>Runs one UI layout update pass so <c>PositionR</c>, <c>SizeR</c>, and <c>NodesR</c> are resolved.</summary>
    internal void Prepare() => windowHost.RaiseUpdate(0.016);

    /// <summary>Releases the headless runtime, sprite batch, font, and fake graphics resources.</summary>
    public void Dispose()
    {
        window.Update -= OnUpdate;
        font.Dispose();
        texture.Dispose();
        runtime.Dispose();
        batch.Dispose();
        graphics.Dispose();
    }

    private void OnUpdate(double delta)
    {
        actions.Update(delta);
        runtime.Update(delta);
    }

    private static Font CreateAsciiFont(IGraphics2DBackend backend)
    {
        var atlasTexture = new Texture2D(backend, (256u, 256u));
        var glyphs = new BitmapFontGlyph[95];

        for (var i = 0; i < glyphs.Length; i++)
        {
            var codePoint = 32 + i;
            glyphs[i] = new(new Rune(codePoint), 0, (0f, 0f), (9f, 12f), (0f, 12f), 10f);
        }

        var metrics = new FontSizeMetrics(12f, -4f, 16f);
        return new(new BitmapFontAtlas(atlasTexture, 16, metrics, glyphs));
    }

    private class FakeGraphics : IGraphics2DBackend
    {
        public int MaxTextureSlots => 16;

        public ITextureBackend CreateTexture(Vec2u size) => new FakeTexture(size);

        public void CopyTextureRegions(
            ITextureBackend source, ITextureBackend destination, ReadOnlySpan<TextureCopyRegion> regions) { }

        public void Flush(
            ReadOnlySpan<SpriteBatchVertex> vertices,
            ReadOnlySpan<SpriteBatchSection> sections,
            ReadOnlySpan<Texture> textures,
            Box2 viewport,
            Vec2 canvasSize) { }

        public void Dispose() { }

        private class FakeTexture(Vec2u size) : ITextureBackend
        {
            public Vec2u Size => size;
            public TextureOrigin Origin => TextureOrigin.TopLeft;
            public void SetSampling(TextureFilter minFilter, TextureFilter magFilter, TextureWrap wrapS, TextureWrap wrapT) { }
            public void Upload(ReadOnlySpan<byte> rgbaBytes, bool generateMipmaps) { }
            public void UploadRegion(Vec2u origin, Vec2u regionSize, ReadOnlySpan<byte> rgbaBytes) { }
            public void Dispose() { }
        }
    }

    private class FakeHost : IWindowHost
    {
        private HostState state = new()
        {
            ClientSize = (1280u, 720u),
            MonitorSize = (1920u, 1080u),
            IsFocused = true,
            Title = "",
            Clipboard = "",
        };

        public event Action? Closing { add { } remove { } }
        public event Action<WindowFrameEvent>? UpdateFrame;
        public event Action<WindowFrameEvent>? RenderFrame { add { } remove { } }
        public event Action<WindowMouseButtonEvent>? MouseDown { add { } remove { } }
        public event Action<WindowMouseButtonEvent>? MouseUp { add { } remove { } }
        public event Action<WindowMouseWheelEvent>? MouseWheel { add { } remove { } }
        public event Action<WindowMouseMoveEvent>? MouseMove { add { } remove { } }
        public event Action<WindowKeyEvent>? KeyDown { add { } remove { } }
        public event Action<WindowKeyEvent>? KeyUp { add { } remove { } }
        public event Action<WindowPositionEvent>? Move { add { } remove { } }
        public event Action<WindowResizeEvent>? Resize { add { } remove { } }
        public event Action<WindowTextInputEvent>? TextInput { add { } remove { } }
        public event Action<bool>? FocusChanged { add { } remove { } }
        public event Action<int, bool>? GamepadConnectionChanged { add { } remove { } }
        public event Action<WindowFileDropEvent>? FilesDropped { add { } remove { } }

        public bool IsExiting => false;
        public Vec2u MonitorSize => state.MonitorSize;
        public float MonitorScale => 1f;
        public bool IsFocused { get => state.IsFocused; set => state.IsFocused = value; }
        public bool IsFullscreen { get => state.IsFullscreen; set => state.IsFullscreen = value; }
        public bool IsVisible { get => state.IsVisible; set => state.IsVisible = value; }
        public Vec2u ClientSize { get => state.ClientSize; set => state.ClientSize = value; }
        public Vec2 MousePosition { get => state.MousePosition; set => state.MousePosition = value; }
        public WindowState WindowState { get => state.WindowState; set => state.WindowState = value; }
        public CursorMode CursorMode { get => state.CursorMode; set => state.CursorMode = value; }
        public CursorShape CursorShape { get => state.CursorShape; set => state.CursorShape = value; }
        public VSyncMode VSyncMode { get => state.VSyncMode; set => state.VSyncMode = value; }
        public int MaxFps { get => state.MaxFps; set => state.MaxFps = value; }
        public int BackgroundMaxFps { get => state.BackgroundMaxFps; set => state.BackgroundMaxFps = value; }
        public int MonitorIndex { get => state.MonitorIndex; set => state.MonitorIndex = value; }
        public string Title { get => state.Title; set => state.Title = value; }
        public string Clipboard { get => state.Clipboard; set => state.Clipboard = value; }

        public void GetMonitors(List<MonitorInfo> destination) => destination.Clear();
        public void Close() { }
        public void CancelClose() { }
        public void SwapBuffers() { }
        public void Run() { }
        public bool TryGetGamepad(int index, out GamepadState gpState) { gpState = default; return false; }
        public bool TryGetGamepadInfo(int index, out GamepadInfo info) { info = default; return false; }

        public bool TryGetRawJoystick(
            int index, Span<float> axes, out int axisCount, Span<byte> buttons,
            out int buttonCount, Span<byte> hats, out int hatCount)
        {
            axisCount = 0;
            buttonCount = 0;
            hatCount = 0;
            return false;
        }

        public bool UpdateGamepadMappings(string mappings) => false;
        public bool TryGetKeyName(Keys key, Span<char> destination, out int written) { written = 0; return false; }
        public void SetIcon(Vec2u size, ReadOnlySpan<Vec4u8> pixels) { }
        public void SetIcons(ReadOnlySpan<WindowIconImage> images) { }

        internal void RaiseUpdate(double delta) => UpdateFrame?.Invoke(new(delta, delta));

        private struct HostState
        {
            public Vec2u ClientSize;
            public Vec2u MonitorSize;
            public Vec2 MousePosition;
            public WindowState WindowState;
            public CursorMode CursorMode;
            public CursorShape CursorShape;
            public VSyncMode VSyncMode;
            public int MaxFps;
            public int BackgroundMaxFps;
            public int MonitorIndex;
            public string Title;
            public string Clipboard;
            public bool IsFocused;
            public bool IsFullscreen;
            public bool IsVisible;
        }
    }
}
