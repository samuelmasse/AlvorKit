namespace AlvorKit;

/// <summary>Binds Shift +/- input actions to UI scale changes.</summary>
[App]
public class AppUiScaleMenu(RootInputActions actions, AppUiScale uiScale)
{
    public void Create(EntMut root)
    {
        actions.DefineContext("Visualizer", InputPriority.Gameplay);
        var scaleUp = actions.DefineDigital("Visualizer", "UiScaleUp", "UI Scale Up", InputBinding.Key(Keys.Equal, InputModifierMask.Shift));
        var scaleDown = actions.DefineDigital("Visualizer", "UiScaleDown", "UI Scale Down", InputBinding.Key(Keys.Minus, InputModifierMask.Shift));

        Node(root)
            .OnUpdateF(() =>
            {
                if (scaleUp.WasRepeated)
                    uiScale.ScaleUp();

                if (scaleDown.WasRepeated)
                    uiScale.ScaleDown();
            });
    }
}
