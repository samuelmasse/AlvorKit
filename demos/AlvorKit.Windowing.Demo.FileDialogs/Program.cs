var config = new ConfigBuilder()
    .WithDescription("Interactive native file and folder dialog demo.")
    .WithEnvPrefix("ALVORKIT_FILEDIALOGS_DEMO")
    .Add<FileDialogsDemoConfig>()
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

var demoConfig = config.Get<FileDialogsDemoConfig>();

using var logging = new LogRuntime();
logging.Start();
var log = logging.Log;

var filters = new FileDialogFilter[]
{
    new("Images", "png,jpg,jpeg,gif"),
    new("Text", "txt,md,json")
};

var glfw = new GlfwBackend();
if (!glfw.Init())
    throw new InvalidOperationException("Failed to initialize GLFW.");

glfw.WindowHint(GlfwWindowHint.ContextVersionMajor, 3);
glfw.WindowHint(GlfwWindowHint.ContextVersionMinor, 3);
glfw.WindowHint(GlfwWindowHint.OpenGLProfile, GlfwOpenGLProfile.CoreProfile);
var window = glfw.CreateWindow(900, 520, "AlvorKit file dialogs", default, default);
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
using var host = new AgentGlfwWindowHost(glfw, window, capture) { VSyncMode = VSyncMode.On };
using var fileDialogHost = new GlfwFileDialogHost(glfw, window);
var dialogs = new FileDialogs(fileDialogHost);
var loop = new WindowLoop(host);
var keyboard = new Keyboard(loop);
var screen = new WindowScreen(loop)
{
    IsVisible = true
};

log.Info("O open file; M open files; S save file; F pick folder; P pick folders; Esc exits.");

loop.Update += Update;
loop.Render += Render;
if (demoConfig.Open)
    Print("Open file", dialogs.OpenFile(filters));
loop.Run();

glfw.DestroyWindow(window);
glfw.Terminate();
return 0;

// Opens each dialog only on its key-press edge and prints cancellation or selected paths.
void Update(double _)
{
    if (keyboard.IsKeyPressed(Keys.Escape))
        screen.Close();
    if (keyboard.IsKeyPressed(Keys.O))
        Print("Open file", dialogs.OpenFile(filters));
    if (keyboard.IsKeyPressed(Keys.M))
        PrintMany("Open files", dialogs.OpenFiles(filters));
    if (keyboard.IsKeyPressed(Keys.S))
        Print("Save file", dialogs.SaveFile(filters, defaultName: "untitled.txt"));
    if (keyboard.IsKeyPressed(Keys.F))
        Print("Pick folder", dialogs.PickFolder());
    if (keyboard.IsKeyPressed(Keys.P))
        PrintMany("Pick folders", dialogs.PickFolders());
}

// Keeps the GLFW swap loop visibly active behind the modal native dialog.
void Render()
{
    gl.ClearColor(0.06f, 0.09f, 0.14f, 1f);
    gl.Clear(GlClearBufferMask.ColorBufferBit);
    gl.ResetClearColor();
}

// Prints a single selection or cancellation.
void Print(string operation, string? path) =>
    log.Info(path is null ? $"{operation}: canceled" : $"{operation}: {path}");

// Prints multiple selections or cancellation.
void PrintMany(string operation, string[]? paths)
{
    if (paths is null)
    {
        log.Info($"{operation}: canceled");
        return;
    }

    log.Info($"{operation}: {paths.Length} selected");
    foreach (var path in paths)
        log.Info($"  {path}");
}
