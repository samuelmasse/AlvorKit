namespace AlvorKit;

/// <summary>Runs the verified FastNoise2 node gallery through the RootLoop sprite pipeline.</summary>
[Root]
internal class FastNoise2DemoState(
    FastNoise2GalleryGraphs graphs,
    RootInputActions actions,
    IGraphics2DBackend graphics,
    RootScreen screen,
    RootBackbuffer backbuffer,
    RootCanvas canvas,
    RootSprites sprites) : State
{
    private static readonly Vec2u InitialSize = (1100u, 720u);

    private FastNoise2Gallery? gallery;
    private DemoInput controls;

    /// <summary>Creates the first typed gallery graph, defines demo actions, and shows the demo window.</summary>
    public override void Load()
    {
        screen.Size = InitialSize;
        actions.DefineContext("Demo", InputPriority.Gameplay);
        controls = new(
            actions.DefineDigital("Demo", "Exit", "Exit", InputBinding.Key(Keys.Escape)),
            actions.DefineDigital("Demo", "Next", "Next Node", InputBinding.Key(Keys.Right)),
            actions.DefineDigital("Demo", "Previous", "Previous Node", InputBinding.Key(Keys.Left)),
            actions.DefineDigital("Demo", "NextMode", "Next Mode", InputBinding.Key(Keys.Space)),
            actions.DefineDigital("Demo", "Reseed", "Reseed", InputBinding.Key(Keys.R)));

        var database = FastNoise2FeatureCatalog.Load();
        gallery = new(graphs, graphics, InitialSize, database);
        LogSelection();

        Console.WriteLine(
            "Controls: Left/Right changes node, Space changes generation mode, R reseeds, " +
            "F11 toggles fullscreen, F12 toggles VSync, Esc exits.");
        screen.IsVisible = true;
    }

    /// <summary>Drops the preview; cached node values retain noise, and the root GL layer owns graphics resources.</summary>
    public override void Unload() => gallery = null;

    /// <summary>Handles feature, generation-shape, seed, and exit controls.</summary>
    public override void Update(double delta)
    {
        if (gallery is not { } featureGallery)
            return;

        if (controls.Exit.WasPressed)
        {
            screen.Close();
            return;
        }

        if (controls.Next.WasPressed)
        {
            featureGallery.Next();
            LogSelection();
        }

        if (controls.Previous.WasPressed)
        {
            featureGallery.Previous();
            LogSelection();
        }

        if (controls.NextMode.WasPressed)
        {
            featureGallery.NextMode();
            LogSelection();
        }

        if (controls.Reseed.WasPressed)
        {
            featureGallery.Reseed();
            LogSelection();
        }
    }

    /// <summary>Clears the backbuffer before the sprite pass draws the generated preview.</summary>
    public override void Render() => backbuffer.Clear((0.015f, 0.018f, 0.025f, 1f));

    /// <summary>Draws the current FastNoise2 output across the visible canvas.</summary>
    public override void Draw()
    {
        if (gallery is not { } featureGallery)
            return;

        sprites.Batch.Draw(featureGallery.Texture, (0f, 0f), new Vec2(canvas.Size.X, canvas.Size.Y), Vec4.One);
    }

    private void LogSelection()
    {
        if (gallery is { } featureGallery)
            Console.WriteLine(featureGallery.Title);
    }

    private readonly record struct DemoInput(
        DigitalAction Exit,
        DigitalAction Next,
        DigitalAction Previous,
        DigitalAction NextMode,
        DigitalAction Reseed);
}
