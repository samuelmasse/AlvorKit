namespace AlvorKit;

/// <summary>Shared root state driving <see cref="MultiApiScene"/>, the selected 3D renderer, and the shared Blend UI overlay.</summary>
[Root]
internal class MultiApiState(
    Log log,
    MultiApiScene scene,
    IMultiApiRenderer renderer,
    IGraphics2DBackend graphics2D,
    RootCube cube,
    RootUi ui,
    RootBlendUi bl,
    RootInputActions actions,
    RootScreen screen,
    RootCanvas canvas,
    RootText text) : State
{
    private Texture2D? texture;
    private EntMut? hudRoot;
    private DemoInput controls;

    /// <summary>Initializes the shared texture, selected 3D renderer, input actions, and interactive Blend HUD.</summary>
    public override void Load()
    {
        actions.DefineContext("Demo", InputPriority.Gameplay);
        controls = new(
            actions.DefineDigital("Demo", "Exit", "Exit", InputBinding.Key(Keys.Escape)),
            actions.DefineDigital("Demo", "TogglePause", "Pause", InputBinding.Key(Keys.Space)),
            actions.DefineDigital("Demo", "NextTheme", "Next Theme", InputBinding.Key(Keys.T)));

        texture = MultiApiScene.CreateCheckerTexture(graphics2D);
        renderer.Load(cube, texture);
        BuildHud();

        screen.Size = (960u, 600u);
        screen.IsVisible = true;
        log.Info($"MultiApi demo running on {scene.ApiLabel}.");
    }

    /// <summary>Disposes HUD nodes, shared texture, and active renderer.</summary>
    public override void Unload()
    {
        if (hudRoot is { } node && node.IsAlive)
            UiSyntax.NodesRemove(ui.Default.Root, node);

        hudRoot = null;
        renderer.Dispose();
        texture?.Dispose();
        texture = null;
    }

    /// <summary>Updates cube motion and demo shortcuts.</summary>
    public override void Update(double delta)
    {
        if (controls.Exit.WasPressed)
        {
            screen.Close();
            return;
        }

        if (controls.TogglePause.WasPressed)
            scene.TogglePause();

        if (controls.NextTheme.WasPressed)
            scene.NextTheme();

        scene.Update(delta);
    }

    /// <summary>Renders the 3D scene through the chosen API backend.</summary>
    public override void Render() => renderer.Render(scene, canvas.Size);

    private void BuildHud()
    {
        UiSyntax.Node(ui.Default.Root, out var container)
            .Mutate(bl.S.Board)
            .SizeRelativeV((1, 1));
        hudRoot = container;

        UiSyntax.Node(container, out var bar)
            .Mutate(bl.S.HorizontalList)
            .IsFloatingV(true)
            .AlignmentV(Alignment.Top | Alignment.Left)
            .OffsetV((16, 16))
            .ColorV(bl.S.Palette.Raised)
            .PaddingV((12, 8, 12, 8))
            .InnerSpacingV(10)
            .Mutate(bl.S.Border);

        UiSyntax.Node(bar)
            .Mutate(bl.S.EmphasisLabel)
            .AlignmentV(Alignment.Vertical)
            .TextV($"API: {scene.ApiLabel}");

        UiSyntax.Node(bar)
            .Mutate(bl.S.ToolbarButton)
            .AlignmentV(Alignment.Vertical)
            .TextF(() => scene.IsPaused ? "Resume" : "Pause")
            .OnClickF(scene.TogglePause);

        UiSyntax.Node(bar)
            .Mutate(bl.S.ToolbarButton)
            .AlignmentV(Alignment.Vertical)
            .TextF(() => text.Format("Speed: {0:F2}x", scene.SpinSpeed))
            .OnClickF(scene.CycleSpeed);

        UiSyntax.Node(bar)
            .Mutate(bl.S.ToolbarButton)
            .AlignmentV(Alignment.Vertical)
            .TextF(() => text.Format("Theme: {0}", scene.ThemeName))
            .OnClickF(scene.NextTheme);

        UiSyntax.Node(container, out var footer)
            .Mutate(bl.S.StatusBar)
            .IsFloatingV(true)
            .AlignmentV(Alignment.Bottom | Alignment.Left)
            .OffsetV((16, -16))
            .SizeRelativeV((0, 0))
            .SizeInnerSumRelativeV((1, 0))
            .SizeV((0, 28))
            .PaddingV((10, 4, 10, 4))
            .Mutate(bl.S.Border);

        UiSyntax.Node(footer)
            .Mutate(bl.S.MutedLabel)
            .TextF(() => text.Format(
                "Shared Blend UI + Shared Scene | Angle {0:F2} rad | Canvas {1}x{2}",
                scene.Angle,
                canvas.Size.X,
                canvas.Size.Y));
    }

    private readonly record struct DemoInput(DigitalAction Exit, DigitalAction TogglePause, DigitalAction NextTheme);
}
