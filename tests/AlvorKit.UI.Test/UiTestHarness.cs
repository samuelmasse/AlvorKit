namespace AlvorKit;

/// <summary>Drives a standalone UI runtime with scripted window input and a recording sprite batch.</summary>
internal class UiTestHarness : IDisposable
{
    private readonly FakeWindowHost host = new();
    private readonly UiTestGraphics backend = new();
    private readonly SpriteBatch batch;
    private readonly WindowLoop window;
    private readonly Mouse mouse;
    private readonly Keyboard keyboard;
    private readonly WindowInput windowInput;
    private readonly InputActions actions;
    private readonly UiRuntime runtime;

    internal FakeWindowHost Host => host;
    internal UiTestGraphics Backend => backend;
    internal SpriteBatch Batch => batch;
    internal WindowLoop Window => window;
    internal Mouse Mouse => mouse;
    internal Keyboard Keyboard => keyboard;
    internal WindowInput WindowInput => windowInput;
    internal InputActions Actions => actions;
    internal UiRuntime Runtime => runtime;
    internal UiRoot Ui => Runtime.Default.Root;
    internal UiScale Scale => Runtime.Scale;
    internal UiContext Context => Runtime.Context;
    internal UiSurfaces Surfaces => Runtime.Surfaces;
    internal UiMouse UiMouse => Runtime.Mouse;
    internal UiFocus Focus => Runtime.Focus;

    internal UiTestHarness()
    {
        window = new(Host);
        mouse = new(Window);
        keyboard = new(Window);
        windowInput = new(Window);
        actions = new(Window);
        batch = new(Backend);
        runtime = new(new WindowCanvas(Window), Keyboard, Mouse, windowInput, actions, Batch.Writer, 1f);
        Window.Update += OnUpdate;
    }

    internal void Frame()
    {
        Host.RaiseUpdate(0.016);
        Host.RaiseRender(0.016);
    }

    internal void Update() => Host.RaiseUpdate(0.016);

    private void OnUpdate(double delta)
    {
        actions.Update(delta);
        runtime.Update(delta);
    }

    internal void Draw()
    {
        Batch.Begin(Runtime.Default.Size);
        Runtime.Draw(Runtime.Default);
        Batch.End();
    }

    internal void MoveMouse(Vec2 position)
    {
        Host.MousePosition = position;
        Host.RaiseMouseMove(position);
    }

    public void Dispose()
    {
        Window.Update -= OnUpdate;
        Runtime.Dispose();
        Batch.Dispose();
        Backend.Dispose();
    }
}
