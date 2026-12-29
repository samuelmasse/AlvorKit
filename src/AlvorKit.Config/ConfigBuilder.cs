namespace AlvorKit;

/// <summary>Composes scoped configuration records across TOML files, environment variables, and CLI arguments.</summary>
public class ConfigBuilder
{
    private readonly List<Type> configTypes = [];
    private readonly List<ConfigTomlLayer> tomlLayers = [];
    private readonly List<(Func<ConfigLoadResult, string?> ResolveDir, string FileName, string SourceLabel)> dynamicLayers = [];
    private string appDescription = string.Empty;
    private string envPrefix = string.Empty;
    private IReadOnlyDictionary<string, string?>? environmentOverride;

    /// <summary>Registers a scope-native configuration record type.</summary>
    public ConfigBuilder Add<TConfig>() where TConfig : class, new() => Add(typeof(TConfig));

    /// <summary>Registers a configuration record type by runtime <see cref="Type"/>.</summary>
    public ConfigBuilder Add(Type configType)
    {
        if (!configTypes.Contains(configType))
            configTypes.Add(configType);

        return this;
    }

    /// <summary>Sets the CLI help description displayed in <c>--help</c>.</summary>
    public ConfigBuilder WithDescription(string description)
    {
        appDescription = description;
        return this;
    }

    /// <summary>Sets the environment variable prefix (for example <c>"SOULSRE"</c> or <c>"CRAFTDIG"</c>).</summary>
    public ConfigBuilder WithEnvPrefix(string prefix)
    {
        envPrefix = prefix;
        return this;
    }

    /// <summary>Overrides the environment variable source (used by isolated tests).</summary>
    public ConfigBuilder WithEnvironment(IReadOnlyDictionary<string, string?> environment)
    {
        environmentOverride = environment;
        return this;
    }

    /// <summary>Appends an optional PascalCase TOML file layer (skipped silently when absent).</summary>
    public ConfigBuilder AddOptionalTomlFile(string filePath, string sourceLabel)
    {
        tomlLayers.Add(new(Path.GetFullPath(filePath), sourceLabel, false, null));
        return this;
    }

    /// <summary>Appends a required PascalCase TOML file layer (fails fast when absent).</summary>
    public ConfigBuilder AddRequiredTomlFile(string filePath, string sourceLabel)
    {
        tomlLayers.Add(new(Path.GetFullPath(filePath), sourceLabel, true, null));
        return this;
    }

    /// <summary>
    /// Appends an optional standalone PascalCase TOML file bound strictly to <typeparamref name="TConfig"/>,
    /// allowing flat root keys inside that file even when <typeparamref name="TConfig"/> declares a <see cref="ConfigSectionAttribute"/>.
    /// </summary>
    public ConfigBuilder AddOptionalTomlFileFor<TConfig>(string filePath, string sourceLabel) where TConfig : class, new()
    {
        Add<TConfig>();
        tomlLayers.Add(new(Path.GetFullPath(filePath), sourceLabel, false, typeof(TConfig)));
        return this;
    }

    /// <summary>
    /// Appends a required standalone PascalCase TOML file bound strictly to <typeparamref name="TConfig"/>,
    /// allowing flat root keys inside that file even when <typeparamref name="TConfig"/> declares a <see cref="ConfigSectionAttribute"/>.
    /// </summary>
    public ConfigBuilder AddRequiredTomlFileFor<TConfig>(string filePath, string sourceLabel) where TConfig : class, new()
    {
        Add<TConfig>();
        tomlLayers.Add(new(Path.GetFullPath(filePath), sourceLabel, true, typeof(TConfig)));
        return this;
    }

    /// <summary>
    /// Adds the standard desktop-game TOML chain: <c>My Games/&lt;Game&gt;/Config.toml</c> and <c>&lt;LaunchDir&gt;/Config.toml</c>
    /// for release builds, or no default files for <c>.Dev</c> builds.
    /// </summary>
    public ConfigBuilder AddDesktopGameLayers(GameUserPaths userPaths, bool isDev)
    {
        if (isDev)
            return this;

        AddOptionalTomlFile(userPaths.ConfigPath, "user-config");
        AddOptionalTomlFile(Path.Combine(GameUserPaths.GetLaunchDirectory(), "Config.toml"), "exe-config");
        return this;
    }

    /// <summary>
    /// Adds the standard dedicated-server TOML chain: Machine, User (<c>%APPDATA%</c> / <c>~/.config</c>),
    /// <c>&lt;LaunchDir&gt;</c>, and <c>&lt;Cwd&gt;</c>.
    /// </summary>
    public ConfigBuilder AddDedicatedServerLayers(string appName, string fileName)
    {
        var machineDir = OperatingSystem.IsWindows()
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), appName)
            : $"/etc/{appName.ToLowerInvariant()}";
        var userDir = OperatingSystem.IsWindows()
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), appName)
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".config", appName.ToLowerInvariant());

        AddOptionalTomlFile(Path.Combine(machineDir, fileName), "machine-config");
        AddOptionalTomlFile(Path.Combine(userDir, fileName), "user-config");
        AddOptionalTomlFile(Path.Combine(GameUserPaths.GetLaunchDirectory(), fileName), "exe-config");
        AddOptionalTomlFile(Path.Combine(Directory.GetCurrentDirectory(), fileName), "cwd-config");
        return this;
    }

    /// <summary>Resolves the standard local-daemon user config file path under <c>%LOCALAPPDATA%</c> or <c>~/.config</c>.</summary>
    public static string ResolveDaemonConfigPath(string toolName, string fileName)
    {
        var dir = OperatingSystem.IsWindows()
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), toolName)
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".config", toolName.ToLowerInvariant());
        return Path.Combine(dir, fileName);
    }

    /// <summary>Adds the standard local-daemon user config file under <c>%LOCALAPPDATA%</c> / <c>~/.config</c>.</summary>
    public ConfigBuilder AddDaemonLayers(string toolName, string fileName)
    {
        AddOptionalTomlFile(ResolveDaemonConfigPath(toolName, fileName), "daemon-config");
        return this;
    }

    /// <summary>Registers a second-pass TOML file resolved from a first-pass config directory (such as <c>RootPath</c>).</summary>
    public ConfigBuilder AddDynamicTomlFile(Func<ConfigLoadResult, string?> resolveDirectory, string fileName, string sourceLabel)
    {
        dynamicLayers.Add((resolveDirectory, fileName, sourceLabel));
        return this;
    }

    /// <summary>Resolves every registered configuration record across defaults, TOML layers, env vars, and CLI flags.</summary>
    public ConfigLoadResult Build(string[] args)
    {
        var schema = new ConfigSchema(CollectionsMarshal.AsSpan(configTypes), envPrefix);
        var cli = ConfigCliParser.Parse(appDescription, schema, args);
        return ConfigResolver.Resolve(schema, tomlLayers, dynamicLayers, cli, ReadEnvironment());
    }

    /// <summary>
    /// Registers every configured option, argument, <c>--config</c>, and <c>--dump-config</c> onto
    /// <paramref name="command"/> and resolves all layers when <paramref name="command"/> is invoked synchronously.
    /// </summary>
    public void BindCommand(Command command, Func<ConfigLoadResult, int> action)
    {
        var schema = new ConfigSchema(CollectionsMarshal.AsSpan(configTypes), envPrefix);
        var bound = ConfigCliParser.Register(command, schema);

        command.SetAction(parseResult =>
        {
            var cli = ConfigCliParser.ExtractParsed(parseResult, bound);
            var resolved = ConfigResolver.Resolve(schema, tomlLayers, dynamicLayers, cli, ReadEnvironment());

            if (resolved.Handled)
            {
                if (resolved.OutputText != null)
                    parseResult.InvocationConfiguration.Output.Write(resolved.OutputText);

                if (resolved.ErrorMessage != null)
                    parseResult.InvocationConfiguration.Error.WriteLine(resolved.ErrorMessage);

                return resolved.ExitCode;
            }

            return action(resolved);
        });
    }

    /// <summary>
    /// Registers every configured option, argument, <c>--config</c>, and <c>--dump-config</c> onto
    /// <paramref name="command"/> and resolves all layers when <paramref name="command"/> is invoked asynchronously.
    /// </summary>
    public void BindCommand(Command command, Func<ConfigLoadResult, CancellationToken, Task<int>> action)
    {
        var schema = new ConfigSchema(CollectionsMarshal.AsSpan(configTypes), envPrefix);
        var bound = ConfigCliParser.Register(command, schema);

        command.SetAction(async (parseResult, cancellation) =>
        {
            var cli = ConfigCliParser.ExtractParsed(parseResult, bound);
            var resolved = ConfigResolver.Resolve(schema, tomlLayers, dynamicLayers, cli, ReadEnvironment());

            if (resolved.Handled)
            {
                if (resolved.OutputText != null)
                    await parseResult.InvocationConfiguration.Output.WriteAsync(resolved.OutputText);

                if (resolved.ErrorMessage != null)
                    await parseResult.InvocationConfiguration.Error.WriteLineAsync(resolved.ErrorMessage);

                return resolved.ExitCode;
            }

            return await action(resolved, cancellation);
        });
    }

    private IReadOnlyDictionary<string, string?> ReadEnvironment()
    {
        if (environmentOverride != null)
            return environmentOverride;

        var map = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);

        foreach (System.Collections.DictionaryEntry entry in Environment.GetEnvironmentVariables())
        {
            if (entry.Key is string key)
                map[key] = entry.Value as string;
        }

        return map;
    }
}
