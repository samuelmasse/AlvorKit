namespace AlvorKit;

/// <summary>Runs scripted agent-window commands against one deterministic host.</summary>
/// <param name="host">Host that receives parsed commands and screenshot renders.</param>
/// <param name="capture">Graphics framebuffer reader used for screenshots and video recording.</param>
/// <param name="audioSinkHost">Optional offline audio sink host tapped when recording audio.</param>
/// <param name="input">Optional command input stream; defaults to standard input.</param>
/// <param name="output">Optional command output stream; defaults to standard output.</param>
/// <param name="screenshotSave">Optional save callback for tests that avoid framebuffer file writes.</param>
internal class AgentWindowCommandLoop(
    AgentGlfwWindowHost host,
    IFramebufferCapture capture,
    IOfflineAudioSinkHost? audioSinkHost,
    TextReader? input,
    TextWriter? output,
    Action<IFramebufferCapture, Vec2u, string>? screenshotSave) : IDisposable
{
    /// <summary>Saves requested screenshots from the host framebuffer.</summary>
    private readonly AgentWindowScreenshot screenshot = new(capture, screenshotSave);
    /// <summary>Owns optional deterministic video/audio recording started via AlvorSense commands.</summary>
    private readonly AgentWindowRecorder recorder = new(host, capture, audioSinkHost);

    /// <summary>Creates a command loop using standard console streams and default PNG saving.</summary>
    internal AgentWindowCommandLoop(
        AgentGlfwWindowHost host,
        IFramebufferCapture capture,
        IOfflineAudioSinkHost? audioSinkHost)
        : this(host, capture, audioSinkHost, null, null, null) { }

    /// <summary>Forwards deterministic host update ticks to any active recording session.</summary>
    internal void OnUpdate(double deltaSeconds) => recorder.OnUpdate(deltaSeconds);

    /// <summary>Runs the interactive command stream until input ends or a quit command is received.</summary>
    internal void Run()
    {
        var writer = output ?? Console.Out;
        var runner = new AgentWindowCommandRunner(host, writer, CapturePng, recorder);
        runner.WriteHelp();

        try
        {
            runner.Run(input ?? Console.In);
        }
        finally
        {
            recorder.Dispose();
        }
    }

    /// <summary>Finalizes any active video recording idempotently.</summary>
    public void Dispose() => recorder.Dispose();

    /// <summary>Renders the current agent frame and writes the selected framebuffer to a PNG file.</summary>
    private void CapturePng(string path) =>
        host.RenderAndCapture(() => screenshot.Save(host.ClientSize, path));
}
