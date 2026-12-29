var config = new ConfigBuilder()
    .WithDescription("AlvorSense visual automation demo game.")
    .WithEnvPrefix("ALVORSENSE_DEMO")
    .Add<AlvorSenseDemoConfig>()
    .Build(args);

if (config.ErrorMessage != null)
{
    Console.Error.WriteLine(config.ErrorMessage);
    return config.ExitCode;
}

if (config.Handled)
{
    if (config.OutputText != null)
        Console.Write(config.OutputText);

    return config.ExitCode;
}

var demoConfig = config.Get<AlvorSenseDemoConfig>();

using var logging = new LogRuntime();
logging.Start();

var glfw = new GlfwBackend();
if (!glfw.Init())
    throw new InvalidOperationException("Failed to initialize GLFW.");

glfw.WindowHint(GlfwWindowHint.ContextVersionMajor, 3);
glfw.WindowHint(GlfwWindowHint.ContextVersionMinor, 3);
glfw.WindowHint(GlfwWindowHint.OpenGLProfile, GlfwOpenGLProfile.CoreProfile);
glfw.WindowHint(GlfwWindowHint.Visible, false);
var window = glfw.CreateWindow(900, 640, "AlvorSense demo game", default, default);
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
var screen = new WindowScreen(loop);
var keyboard = new Keyboard(loop);
var mouse = new Mouse(loop);
var input = new WindowInput(loop);

gl.GetString(GlStringName.Version, out var version);
gl.GetString(GlStringName.ShadingLanguageVersion, out var glsl);
logging.Log.Info("OpenGL {0} (GLSL {1}) - read AGENT_GOAL.md and solve the AlvorSense demo game.", version, glsl);

var renderer = AlvorSenseDemoRenderer.Load(gl);
var state = new AlvorSenseDemoState();
double totalSeconds = 0;

input.Track = true;
screen.IsVisible = true;
loop.Update += Update;
loop.Render += Render;
loop.Run();

var result = JsonSerializer.Serialize(state.CreateResult(TimeSpan.FromSeconds(totalSeconds)));
logging.Flush();
Console.WriteLine($"ALVORSENSE_DEMO_RESULT {result}");
if (!string.IsNullOrWhiteSpace(demoConfig.ResultPath))
{
    Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(demoConfig.ResultPath))!);
    File.WriteAllText(demoConfig.ResultPath, result);
}

renderer.Dispose();
glfw.DestroyWindow(window);
glfw.Terminate();
return 0;

// Advances player movement, mouse locks, text locks, and close handling from windowing facades.
void Update(double elapsedSeconds)
{
    totalSeconds += elapsedSeconds;

    if (keyboard.IsKeyPressed(Keys.Escape))
        screen.Close();

    state.Update(keyboard, mouse, (float)elapsedSeconds);
}

// Draws one game frame through the current agent GLFW host OpenGL context.
void Render()
{
    var width = ((int)canvas.Size.X);
    var height = ((int)canvas.Size.Y);
    gl.Viewport(0, 0, width, height);
    gl.ClearColor(0.055f, 0.065f, 0.075f, 1f);
    gl.Clear(GlClearBufferMask.ColorBufferBit);
    renderer.Render(state, (float)totalSeconds, width, height);
    gl.ResetClearColor();
    gl.ResetViewport();
}
