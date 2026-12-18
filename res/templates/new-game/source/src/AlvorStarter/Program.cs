var paths = new GameUserPaths("AlvorStarter");
RootLoop.Run<AlvorStarter.RootLoadState>(
    new GlfwOpenGLHost(),
    new UiSetup(),
    new EngineShortcutsSetup(),
    new PerfOverlaySetup(),
    new WindowConfigSetup(paths.WindowConfigPath),
    new InputConfigSetup(paths.ControlsConfigPath));
