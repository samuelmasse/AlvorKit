namespace AlvorKit;

/// <summary>Connects <see cref="WorkbenchDriver"/> to a live <see cref="IAgentWindowHost"/> and <see cref="RootUi"/>.</summary>
/// <param name="windowHost">Active window host providing deterministic synthetic pointer input.</param>
/// <param name="ui">Live root UI runtime stepped between synthetic interactions.</param>
/// <param name="inputActions">Central input actions updated alongside UI ticks.</param>
internal class WorkbenchAgentInputBridge(
    IWindowHost windowHost,
    RootUi ui,
    RootInputActions inputActions) : IWorkbenchInputBridge
{
    /// <inheritdoc />
    public void ClickPointer(Vec2 screenPosition)
    {
        if (windowHost is IAgentWindowHost agent)
        {
            agent.ClickPointer(screenPosition);
            return;
        }

        windowHost.MousePosition = screenPosition;
        StepFrame(WorkbenchDriver.DefaultDeltaSeconds);
    }

    /// <inheritdoc />
    public void HoverPointer(Vec2 screenPosition)
    {
        if (windowHost is IAgentWindowHost agent)
        {
            agent.HoverPointer(screenPosition);
            return;
        }

        windowHost.MousePosition = screenPosition;
        StepFrame(WorkbenchDriver.DefaultDeltaSeconds);
    }

    /// <inheritdoc />
    public void PressKey(Keys key)
    {
        if (windowHost is IAgentWindowHost agent)
        {
            agent.PressKey(key);
            return;
        }

        if (key == Keys.Tab)
            ui.Focus.SetKeyboardMode(true);

        StepFrame(WorkbenchDriver.DefaultDeltaSeconds);
    }

    private static readonly Vec2 OffCanvasPointer = new(-10000f, -10000f);

    /// <inheritdoc />
    public void ResetInputState()
    {
        ui.Tooltip.Hide();
        ui.Mouse.Release();
        ui.Focus.ClearKeyboardNavigation();
        ui.Focus.Focus(default, false);

        if (windowHost is IAgentWindowHost agent)
            agent.HoverPointer(OffCanvasPointer);
        else windowHost.MousePosition = OffCanvasPointer;

        StepFrame(WorkbenchDriver.DefaultDeltaSeconds);
    }

    /// <inheritdoc />
    public void StepFrame(double dt)
    {
        inputActions.Update(dt);
        ui.Update(dt);
    }
}
