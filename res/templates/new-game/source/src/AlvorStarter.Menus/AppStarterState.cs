namespace AlvorStarter;

/// <summary>Runs the starter scene, including raw GL, sprite batch drawing, input actions, and UI.</summary>
[App]
public class AppStarterState(
    RootBackbuffer backbuffer,
    RootInputActions actions,
    RootScreen screen,
    RootUi ui,
    RootBlendUi bl,
    AppCounter counter,
    AppGlTriangle triangle,
    AppSpriteScene spriteScene,
    AppMainMenu menu) : State
{
    private EntMut menuNode;
    private DigitalAction exitAction;
    private DigitalAction incrementAction;

    /// <summary>Initializes starter actions, graphics resources, and the starter menu.</summary>
    public override void Load()
    {
        actions.DefineContext("Starter", InputPriority.Gameplay);
        exitAction = actions.DefineDigital("Starter", "Exit", "Exit", InputBinding.Key(Keys.Escape));
        incrementAction = actions.DefineDigital(
            "Starter", "Increment", "Count +1", InputBinding.Key(Keys.Space), InputBinding.Gamepad(GamepadButtons.A));

        triangle.Load();
        menuNode = Node(ui.Default.Root)
            .SizeRelativeV((1, 1));
        {
            menu.Create(menuNode);
        }
        screen.IsVisible = true;
    }

    /// <summary>Unmounts the menu and releases pointer input.</summary>
    public override void Unload()
    {
        if (menuNode != default)
            NodesRemove(ui.Default.Root, menuNode);

        ui.Mouse.Release();
    }

    /// <summary>Updates action input and sprite-batch animation state.</summary>
    public override void Update(double delta)
    {
        if (exitAction.WasPressed)
            screen.Close();

        if (incrementAction.WasPressed)
            counter.Increment();

        spriteScene.Update(delta);
    }

    /// <summary>Clears the frame and draws the raw GL triangle.</summary>
    public override void Render()
    {
        backbuffer.Clear(bl.S.Palette.AppBackground);
        triangle.Render();
    }

    /// <summary>Draws the direct sprite-batch starter layer.</summary>
    public override void Draw() => spriteScene.Draw();
}
