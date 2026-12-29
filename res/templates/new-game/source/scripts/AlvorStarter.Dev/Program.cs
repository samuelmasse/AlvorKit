return GameLauncher.RunDev<AlvorStarter.RootLoadState>(
    new GameLaunchSpec
    {
        GameName = "AlvorStarter",
        EnvPrefix = "ALVORSTARTER",
        Description = "Alvor Starter",
        CreateGraphicsHost = static () => new GlfwOpenGLHost(),
        CreateSharedSetups = static (_, _) =>
        [
            new UiSetup(),
            new EngineShortcutsSetup(),
            new PerfOverlaySetup(),
        ],
    },
    args,
    new BridgeSetup());
