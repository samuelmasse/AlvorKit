var config = new ConfigBuilder()
    .WithDescription("Interactive FastNoise2 demo and feature catalog verifier.")
    .WithEnvPrefix("ALVORKIT_FASTNOISE2_DEMO")
    .Add<FastNoise2DemoConfig>()
    .Build(args);

if (config.ErrorMessage != null)
{
    Console.Error.WriteLine(config.ErrorMessage);
    return config.ExitCode;
}

if (config.Handled)
{
    if (config.OutputText != null)
        Console.Write(config.OutputText);

    return config.ExitCode;
}

if (config.Get<FastNoise2DemoConfig>().Verify)
{
    var database = FastNoise2FeatureCatalog.Load();
    var verifier = new FastNoise2FeatureVerifier(new FnBackend(), database);
    verifier.Verify();
    return 0;
}

RootLoop.Run<FastNoise2DemoState>(new GlfwOpenGLHost(), new EngineShortcutsSetup());
return 0;
