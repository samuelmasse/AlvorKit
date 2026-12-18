namespace AlvorKit;

/// <summary>Maps visualizer input actions onto app and UI commands.</summary>
[App]
public class AppShortcuts
{
    private readonly AppSession session;
    private readonly ShortcutActions map;

    public AppShortcuts(RootInputActions actions, AppSession session)
    {
        this.session = session;
        actions.DefineContext("Visualizer", InputPriority.Gameplay);
        map = new(
            actions.DefineDigital("Visualizer", "PrevScenario", "Previous Scenario", InputBinding.WheelUp(), InputBinding.Key(Keys.Tab, InputModifierMask.Shift)),
            actions.DefineDigital("Visualizer", "NextScenario", "Next Scenario", InputBinding.WheelDown(), InputBinding.Key(Keys.Tab)),
            actions.DefineDigital("Visualizer", "ClosePicker", "Close Picker", InputBinding.Key(Keys.Escape)),
            actions.DefineDigital("Visualizer", "TogglePlayback", "Play / Pause", InputBinding.Key(Keys.Space)),
            actions.DefineDigital("Visualizer", "ToggleLabels", "Toggle Labels", InputBinding.Key(Keys.L)),
            actions.DefineDigital("Visualizer", "TogglePadding", "Toggle Padding", InputBinding.Key(Keys.A)),
            actions.DefineDigital("Visualizer", "NextMemoryMode", "Memory Mode", InputBinding.Key(Keys.M)),
            actions.DefineDigital("Visualizer", "NextTimelineMode", "Timeline Mode", InputBinding.Key(Keys.T)),
            actions.DefineDigital("Visualizer", "StepForward", "Step Forward", InputBinding.Key(Keys.Right)),
            actions.DefineDigital("Visualizer", "StepBackward", "Step Backward", InputBinding.Key(Keys.Left)),
            actions.DefineDigital("Visualizer", "Reset", "Reset Scenario", InputBinding.Key(Keys.R)),
            actions.DefineDigital("Visualizer", "JumpToPack", "Jump to Pack", InputBinding.Key(Keys.P)),
            actions.DefineDigital("Visualizer", "Faster", "Faster", InputBinding.Key(Keys.Equal)),
            actions.DefineDigital("Visualizer", "Slower", "Slower", InputBinding.Key(Keys.Minus)));
    }

    public void Update()
    {
        if (map.PrevScenario.WasPressed)
            session.PreviousScenario();
        else if (map.NextScenario.WasPressed)
            session.NextScenario();

        if (session.ScenarioPickerOpen && map.ClosePicker.WasPressed)
            session.CloseScenarioPicker();

        if (map.TogglePlayback.WasPressed) session.TogglePlayback();
        if (map.ToggleLabels.WasPressed) session.ToggleLabels();
        if (map.TogglePadding.WasPressed) session.TogglePadding();
        if (map.NextMemoryMode.WasPressed) session.NextMemoryOverlayMode();
        if (map.NextTimelineMode.WasPressed) session.NextTimelineOverlayMode();
        if (map.StepForward.WasRepeated) session.StepForward();
        if (map.StepBackward.WasRepeated) session.StepBackward();
        if (map.Reset.WasPressed) session.ResetScenario();
        if (map.JumpToPack.WasPressed) session.JumpToPack();
        if (map.Faster.WasRepeated) session.Faster();
        if (map.Slower.WasRepeated) session.Slower();
    }

    private readonly record struct ShortcutActions(
        DigitalAction PrevScenario,
        DigitalAction NextScenario,
        DigitalAction ClosePicker,
        DigitalAction TogglePlayback,
        DigitalAction ToggleLabels,
        DigitalAction TogglePadding,
        DigitalAction NextMemoryMode,
        DigitalAction NextTimelineMode,
        DigitalAction StepForward,
        DigitalAction StepBackward,
        DigitalAction Reset,
        DigitalAction JumpToPack,
        DigitalAction Faster,
        DigitalAction Slower);
}
