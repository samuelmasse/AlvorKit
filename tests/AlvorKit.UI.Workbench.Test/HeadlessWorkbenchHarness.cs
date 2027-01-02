namespace AlvorKit;

/// <summary>Headless <see cref="UiRuntime"/> and <see cref="IWorkbenchInputBridge"/> harness for GPU-free workbench tests.</summary>
internal class HeadlessWorkbenchHarness : IWorkbenchInputBridge, IDisposable
{
    private readonly HeadlessWindowHost host = new();
    private readonly HeadlessGraphicsBackend graphics = new();
    private readonly WindowLoop window;
    private readonly SpriteBatch batch;
    private readonly InputActions actions;
    private readonly UiRuntime ui;
    private readonly EntMut slot;

    internal UiRuntime Ui => ui;
    internal EntMut Slot => slot;
    internal HeadlessWindowHost Host => host;

    internal HeadlessWorkbenchHarness()
    {
        window = new(host);
        var mouse = new Mouse(window);
        var keyboard = new Keyboard(window);
        var windowInput = new WindowInput(window);
        actions = new(window);
        batch = new(graphics);
        ui = new(new WindowCanvas(window), keyboard, mouse, windowInput, actions, batch.Writer, 1f);
        window.Update += OnWindowUpdate;

        Node((EntMut)ui.Default.Root, out var mountSlot)
            .SizeRelativeV((1, 1));
        slot = mountSlot;
    }

    /// <summary>Clears all mounted story nodes from the slot and reclaims UI Ents immediately.</summary>
    internal void ClearSlot()
    {
        NodesClear(slot);
        ui.Tooltip.Hide();
        ui.Mouse.Release();
        ui.Default.Root.Cleanup();
    }

    /// <inheritdoc />
    public void ClickPointer(Vec2 screenPosition)
    {
        host.RaiseMouseMove(screenPosition);
        StepFrame(WorkbenchDriver.DefaultDeltaSeconds);
        host.RaiseMouseDown(MouseButton.Left);
        StepFrame(WorkbenchDriver.DefaultDeltaSeconds);
        host.RaiseMouseUp(MouseButton.Left);
        StepFrame(WorkbenchDriver.DefaultDeltaSeconds);
    }

    /// <inheritdoc />
    public void HoverPointer(Vec2 screenPosition)
    {
        host.RaiseMouseMove(screenPosition);
        StepFrame(WorkbenchDriver.DefaultDeltaSeconds);
        StepFrame(WorkbenchDriver.DefaultDeltaSeconds);
    }

    /// <inheritdoc />
    public void PressKey(Keys key)
    {
        host.RaiseKeyDown(key);
        StepFrame(WorkbenchDriver.DefaultDeltaSeconds);
        host.RaiseKeyUp(key);
        StepFrame(WorkbenchDriver.DefaultDeltaSeconds);
    }

    /// <inheritdoc />
    public void ResetInputState()
    {
        ui.Tooltip.Hide();
        ui.Mouse.Release();
        ui.Focus.ClearKeyboardNavigation();
        ui.Focus.Focus(default, false);
        host.RaiseMouseMove(new(-10000f, -10000f));
        StepFrame(WorkbenchDriver.DefaultDeltaSeconds);
    }

    /// <inheritdoc />
    public void StepFrame(double dt)
    {
        host.RaiseUpdate(dt);
        batch.Begin(ui.Default.Size);
        ui.Draw(ui.Default);
        batch.End();
        host.RaiseRender(dt);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        window.Update -= OnWindowUpdate;
        ui.Dispose();
        batch.Dispose();
        graphics.Dispose();
    }

    private void OnWindowUpdate(double dt)
    {
        actions.Update(dt);
        ui.Update(dt);
    }
}
