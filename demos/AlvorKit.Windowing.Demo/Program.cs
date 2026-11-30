const int MaxColorStep = 10;
using var logging = new LogRuntime();
logging.Start();
var log = logging.Log;

var random = new Random(43);

var glfw = new GlfwBackend();
if (!glfw.Init())
    throw new InvalidOperationException("Failed to initialize GLFW.");

glfw.WindowHint(GlfwWindowHint.ContextVersionMajor, 3);
glfw.WindowHint(GlfwWindowHint.ContextVersionMinor, 3);
glfw.WindowHint(GlfwWindowHint.OpenGLProfile, GlfwOpenGLProfile.CoreProfile);
glfw.WindowHint(GlfwWindowHint.Visible, false);
var window = glfw.CreateWindow(960, 640, "AlvorKit.Windowing demo", default, default);
if (window == default)
{
    glfw.Terminate();
    throw new InvalidOperationException("Failed to create the GLFW window.");
}

glfw.MakeContextCurrent(window);
var gl = new GlLayer(new GlBackend(glfw.GetProcAddress));
var capture = new DelegateFramebufferCapture(size =>
{
    var w = (int)Math.Max(1u, size.X);
    var h = (int)Math.Max(1u, size.Y);
    var raw = new byte[w * h * 4];
    gl.ReadPixels(((uint)w, (uint)h), GlPixelFormat.Rgba, GlPixelType.UnsignedByte, raw);
    var topDown = new byte[raw.Length];
    var stride = w * 4;

    for (var y = 0; y < h; y++)
        raw.AsSpan((h - 1 - y) * stride, stride).CopyTo(topDown.AsSpan(y * stride, stride));

    return topDown;
});
using var host = new AgentGlfwWindowHost(glfw, window, capture)
{
    IsVSyncEnabled = true
};
var loop = new WindowLoop(host);
var canvas = new WindowCanvas(loop);

gl.GetString(GlStringName.Version, out var version);
log.Info($"OpenGL {version} - Esc exits; F11 fullscreen; F12 vsync; arrows, mouse, wheel, and text are tracked.");

RunDemoLoop(loop, canvas, gl);
glfw.DestroyWindow(window);
glfw.Terminate();
return 0;

// Wires the windowing facades, demo controls, update logic, and OpenGL rendering.
void RunDemoLoop(WindowLoop loop, WindowCanvas canvas, GlLayer gl)
{
    var mouse = new Mouse(loop);
    var keyboard = new Keyboard(loop);
    var input = new WindowInput(loop);
    var controls = new Controls(loop);
    var screen = new WindowScreen(loop);
    var index = MaxColorStep / 2;
    var lastCanvasSize = Vec2u.Zero;
    var lastMousePosition = Vec2.Zero;
    var lastFullscreen = false;
    var lastVSync = true;
    var frameTime = 0d;

    BindDemoControls(controls);
    input.Track = true;
    input.Clipboard = "AlvorKit.Windowing clipboard text";
    loop.Update += Update;
    loop.Frame += (dt) => frameTime = dt;
    loop.Render += Render;

    screen.Title = "AlvorKit.Windowing demo";
    screen.IsVSyncEnabled = true;
    screen.IsVisible = true;
    loop.Run();

    // Reads the facade objects so the demo shows the windowing layer rather than raw host calls.
    void Update(double dt)
    {
        if (keyboard.IsKeyPressed(Keys.Escape))
            screen.Close();

        if (canvas.Size != lastCanvasSize)
        {
            log.Info($"Canvas {canvas.Size}, monitor {screen.MonitorSize}, scale {screen.MonitorScale:0.##}");
            lastCanvasSize = canvas.Size;
        }

        if (mouse.Position != lastMousePosition)
        {
            log.Debug($"Mouse {mouse.Position}, delta {mouse.Delta}, wheel {mouse.Wheel}");
            lastMousePosition = mouse.Position;
        }

        if (keyboard.Text.Count > 0)
        {
            foreach (var rune in keyboard.Text)
                log.Debug($"Text '{rune}', clipboard '{input.Clipboard}'");
        }

        if (screen.IsFullscreen != lastFullscreen || screen.IsVSyncEnabled != lastVSync)
        {
            log.Info("Fullscreen {0}, vsync {1}", screen.IsFullscreen, screen.IsVSyncEnabled);
            lastFullscreen = screen.IsFullscreen;
            lastVSync = screen.IsVSyncEnabled;
        }

        if (controls["Previous"].Run() || mouse.IsMainPressed())
            index--;

        if (controls["Next"].Run() || mouse.IsSecondaryPressed())
            index++;

        if (controls["Randomize"].Run())
            index += random.Next(MaxColorStep + 1);
    }

    // Clears the OpenGL backbuffer using current input state to make the loop visibly alive.
    void Render()
    {
        var step = Math.Abs(index % MaxColorStep) / (float)MaxColorStep;
        var pulse = Math.Clamp((float)frameTime * 60f, 0f, 1f);
        gl.Viewport(canvas.Size);
        gl.ClearColor(0.05f + pulse * 0.05f, step, 0.12f, 1f);
        gl.Clear(GlClearBufferMask.ColorBufferBit);
        gl.ResetClearColor();
        gl.ResetViewport();
    }
}

// Adds a few named controls so key, repeat, mouse, wheel, and modifier behavior are easy to try.
void BindDemoControls(Controls controls)
{
    var previous = controls["Previous"];
    previous.Bind(new() { KeyPress = Keys.Comma });
    previous.Bind(new() { KeyPressRepeat = Keys.Left });
    previous.Bind(new() { MouseScroll = MouseScrollDirection.Up });

    var next = controls["Next"];
    next.Bind(new() { KeyPress = Keys.Period });
    next.Bind(new() { KeyPressRepeat = Keys.Right });
    next.Bind(new() { MouseScroll = MouseScrollDirection.Down });

    var randomize = controls["Randomize"];
    randomize.Bind(new() { KeyPress = Keys.R });
    randomize.Bind(new()
    {
        KeyDown = Keys.E,
        Alt = KeyModifierState.Down,
        Control = KeyModifierState.Down,
        Shift = KeyModifierState.Up
    });
}
