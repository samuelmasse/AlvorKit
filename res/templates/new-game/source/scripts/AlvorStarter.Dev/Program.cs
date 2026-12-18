RootLoop.Run<AlvorStarter.RootLoadState>(
    new GlfwOpenGLHost(),
    new UiSetup(),
    new EngineShortcutsSetup(),
    new PerfOverlaySetup(),
    new BridgeSetup());
