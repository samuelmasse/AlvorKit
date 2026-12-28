namespace AlvorKit;

/// <summary>
/// Shared entry point for Release (<c>WinExe</c>) and <c>.Dev</c> (<c>Exe</c>) AlvorKit desktop game launchers.
/// </summary>
[ExcludeFromCodeCoverage]
public static class GameLauncher
{
    /// <summary>Runs a Release desktop game using layered <c>Config.toml</c>, <c>Window.toml</c>, and <c>Controls.toml</c>.</summary>
    public static int RunRelease<TBootState>(GameLaunchSpec spec, string[] args) where TBootState : State =>
        Run<TBootState>(spec, args, false, []);

    /// <summary>Runs a <c>.Dev</c> desktop game isolated from personal <c>My Games</c> config files, applying dev setups.</summary>
    public static int RunDev<TBootState>(
        GameLaunchSpec spec,
        string[] args,
        params ReadOnlySpan<IRootSetup> devSetups) where TBootState : State =>
        Run<TBootState>(spec, args, true, devSetups);

    private static int Run<TBootState>(
        GameLaunchSpec spec,
        string[] args,
        bool isDev,
        ReadOnlySpan<IRootSetup> devSetups) where TBootState : State
    {
        var userPaths = new GameUserPaths(spec.GameName);
        var builder = new ConfigBuilder()
            .WithDescription(spec.Description)
            .WithEnvPrefix(spec.EnvPrefix)
            .Add<RootLaunchConfig>()
            .AddDesktopGameLayers(userPaths, isDev);
        spec.ConfigureConfig?.Invoke(builder);

        var config = builder.Build(args);

        if (config.ErrorMessage != null)
        {
            WriteCliOutput(config.ErrorMessage, true, !isDev);
            return config.ExitCode;
        }

        if (config.Handled)
        {
            if (!string.IsNullOrEmpty(config.OutputText))
                WriteCliOutput(config.OutputText, false, !isDev);

            return config.ExitCode;
        }

        var launchConfig = config.Get<RootLaunchConfig>();
        var emitBanner = isDev || launchConfig.LogLevel >= LogLevel.Debug;
        var setups = new List<IRootSetup>
        {
            new RootConfigSetup(config, emitBanner),
        };
        setups.AddRange(spec.CreateSharedSetups(config, userPaths));

        if (!isDev)
        {
            setups.Add(new WindowConfigSetup(userPaths.WindowConfigPath));
            setups.Add(new InputConfigSetup(userPaths.ControlsConfigPath));
        }

        foreach (var devSetup in devSetups)
            setups.Add(devSetup);

        RootLoop.Run<TBootState>(
            spec.CreateGraphicsHost(),
            CollectionsMarshal.AsSpan(setups),
            root =>
            {
                root.Handler(new RootConfigHandler(config));
                root.Add(config);
                root.Add(userPaths);
                spec.ConfigureRoot?.Invoke(root);
            });
        return 0;
    }

    private static void WriteCliOutput(string text, bool isError, bool attachParentConsole)
    {
        if (attachParentConsole)
        {
            ParentConsoleAttacher.WriteCliOutput(text, isError);
            return;
        }

        var writer = isError ? Console.Error : Console.Out;
        writer.Write(text);

        if (!text.EndsWith('\n'))
            writer.WriteLine();
    }
}
