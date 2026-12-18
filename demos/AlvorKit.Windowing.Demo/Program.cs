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
    VSyncMode = VSyncMode.On
};
var loop = new WindowLoop(host);
var canvas = new WindowCanvas(loop);

gl.GetString(GlStringName.Version, out var version);
log.Info($"OpenGL {version} - Esc exits; F11 fullscreen; F12 vsync; arrows, mouse, wheel, gamepads, and text are tracked.");

RunDemoLoop(loop, canvas, gl);
glfw.DestroyWindow(window);
glfw.Terminate();
return 0;

void RunDemoLoop(WindowLoop loop, WindowCanvas canvas, GlLayer gl)
{
    var mouse = new Mouse(loop);
    var keyboard = new Keyboard(loop);
    var input = new WindowInput(loop);
    var actions = new InputActions(loop);
    var screen = new WindowScreen(loop);
    var index = MaxColorStep / 2;
    var lastCanvasSize = Vec2u.Zero;
    var lastMousePosition = Vec2.Zero;
    var lastFullscreen = false;
    var lastVSync = VSyncMode.On;
    var frameTime = 0d;

    actions.DefineContext("Demo", InputPriority.Gameplay);
    var exit = actions.DefineDigital("Demo", "Exit", "Exit", InputBinding.Key(Keys.Escape), InputBinding.Gamepad(GamepadButtons.Back));
    var toggleFullscreen = actions.DefineDigital("Demo", "Fullscreen", "Fullscreen", InputBinding.Key(Keys.F11));
    var toggleVSync = actions.DefineDigital("Demo", "VSync", "VSync", InputBinding.Key(Keys.F12));
    var previous = actions.DefineDigital(
        "Demo", "Previous", "Previous",
        InputBinding.Key(Keys.Comma), InputBinding.Key(Keys.Left), InputBinding.WheelUp(),
        InputBinding.Mouse(MouseButton.Left), InputBinding.Gamepad(GamepadButtons.DPadLeft));
    var next = actions.DefineDigital(
        "Demo", "Next", "Next",
        InputBinding.Key(Keys.Period), InputBinding.Key(Keys.Right), InputBinding.WheelDown(),
        InputBinding.Mouse(MouseButton.Right), InputBinding.Gamepad(GamepadButtons.DPadRight));
    var randomize = actions.DefineDigital(
        "Demo", "Randomize", "Randomize",
        InputBinding.Key(Keys.R),
        InputBinding.Key(Keys.E, InputModifierMask.Control | InputModifierMask.Alt),
        InputBinding.Gamepad(GamepadButtons.Y));

    input.Track = true;
    input.Clipboard = "AlvorKit.Windowing clipboard text";
    loop.Update += Update;
    loop.Frame += dt => frameTime = dt;
    loop.Render += Render;

    screen.VSyncMode = VSyncMode.On;
    screen.IsVisible = true;
    loop.Run();

    void Update(double dt)
    {
        actions.Update(dt);

        if (exit.WasPressed)
            screen.Close();

        if (toggleFullscreen.WasPressed)
            screen.ToggleFullscreen();

        if (toggleVSync.WasPressed)
            screen.VSyncMode = screen.VSyncMode == VSyncMode.Off ? VSyncMode.On : VSyncMode.Off;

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

        if (screen.IsFullscreen != lastFullscreen || screen.VSyncMode != lastVSync)
        {
            log.Info("Fullscreen {0}, vsync {1}", screen.IsFullscreen, screen.VSyncMode);
            lastFullscreen = screen.IsFullscreen;
            lastVSync = screen.VSyncMode;
        }

        if (previous.WasRepeated)
            index--;

        if (next.WasRepeated)
            index++;

        if (randomize.WasPressed)
            index += random.Next(MaxColorStep + 1);
    }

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
