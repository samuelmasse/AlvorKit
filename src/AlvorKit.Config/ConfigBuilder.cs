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

    /// <summary>Adds the standard local-daemon user config file under <c>%LOCALAPPDATA%</c> / <c>~/.config</c>.</summary>
    public ConfigBuilder AddDaemonLayers(string toolName, string fileName)
    {
        var dir = OperatingSystem.IsWindows()
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), toolName)
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".config", toolName.ToLowerInvariant());
        AddOptionalTomlFile(Path.Combine(dir, fileName), "daemon-config");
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

        if (cli.HelpRequested)
            return new([], [], [], true, 0, cli.HelpText, null);

        if (cli.ErrorMessage != null)
            return new([], [], [], true, 2, null, cli.ErrorMessage);

        var env = ReadEnvironment();
        var pass1 = ResolvePass(schema, tomlLayers, cli, env);

        if (pass1.ErrorMessage != null || dynamicLayers.Count == 0)
            return FinalizeResult(pass1, cli.DumpConfig);

        var expandedLayers = new List<ConfigTomlLayer>(tomlLayers);
        var addedDynamic = false;

        foreach (var (resolveDir, fileName, label) in dynamicLayers)
        {
            var dir = resolveDir(pass1);

            if (string.IsNullOrWhiteSpace(dir))
                continue;

            var candidate = Path.GetFullPath(Path.Combine(dir, fileName));
            var alreadyPresent = expandedLayers.Any(l => PathsEqual(l.FilePath, candidate));

            if (!alreadyPresent)
            {
                expandedLayers.Add(new(candidate, label, false, null));
                addedDynamic = true;
            }
        }

        if (!addedDynamic)
            return FinalizeResult(pass1, cli.DumpConfig);

        var pass2 = ResolvePass(schema, expandedLayers, cli, env);
        return FinalizeResult(pass2, cli.DumpConfig);
    }

    private ConfigLoadResult ResolvePass(
        ConfigSchema schema,
        IReadOnlyList<ConfigTomlLayer> baseLayers,
        ConfigCliParser.ParsedCli cli,
        IReadOnlyDictionary<string, string?> env)
    {
        var instances = new Dictionary<Type, object>();
        var originMap = new Dictionary<ConfigPropertySpec, (object? Value, string Source)>();
        var loadedFiles = new List<string>();
        var loadedFileSet = new HashSet<string>(OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);

        foreach (var type in schema.ConfigTypes)
            instances[type] = ConfigSchema.CreateDefaults(type);

        foreach (var spec in schema.Properties)
            originMap[spec] = (spec.DefaultValue, "default");

        var layers = new List<ConfigTomlLayer>(baseLayers);

        if (!string.IsNullOrWhiteSpace(cli.ExplicitConfigPath))
            layers.Add(new(Path.GetFullPath(cli.ExplicitConfigPath), $"--config:{cli.ExplicitConfigPath}", true, null));

        foreach (var layer in layers)
        {
            if (!File.Exists(layer.FilePath))
            {
                if (layer.Required)
                    return ErrorResult($"Configuration file not found: '{layer.FilePath}'.");

                continue;
            }

            if (!loadedFileSet.Add(layer.FilePath))
                continue;

            if (!ConfigTomlReader.TryReadFile(layer.FilePath, schema, layer.ScopedConfigType, out var fileValues, out var fileErr))
                return ErrorResult(fileErr!);

            loadedFiles.Add(layer.FilePath);

            foreach (var (spec, value) in fileValues)
                ApplyValue(instances, originMap, spec, value, $"toml:{layer.FilePath}");
        }

        foreach (var spec in schema.Properties)
        {
            if (string.IsNullOrEmpty(spec.EnvVarName))
                continue;

            if (!env.TryGetValue(spec.EnvVarName, out var raw) || raw == null)
                continue;

            if (!ConfigValueParser.TryParseString(raw, spec.Property.PropertyType, out var parsed, out var envErr))
                return ErrorResult($"Environment variable '{spec.EnvVarName}': {envErr}.");

            ApplyValue(instances, originMap, spec, parsed, $"env:{spec.EnvVarName}");
        }

        foreach (var (spec, value) in cli.Values)
            ApplyValue(instances, originMap, spec, value, $"cli:{spec.CliOptionName}");

        var origins = schema.Properties
            .Select(spec =>
            {
                var (val, src) = originMap[spec];
                var key = string.IsNullOrEmpty(spec.SectionName) ? spec.TomlKey : $"{spec.SectionName}.{spec.TomlKey}";
                return new ConfigValueOrigin(spec.ConfigType.Name, key, ConfigValueParser.FormatDisplay(val, spec.IsSecret), src);
            })
            .ToArray();

        return new(instances, origins, [.. loadedFiles], false, 0, null, null);
    }

    private static ConfigLoadResult FinalizeResult(ConfigLoadResult result, bool dumpConfig)
    {
        if (result.ErrorMessage != null || !dumpConfig)
            return result;

        var dumpText = result.FormatProvenanceDump();
        return new([], [.. result.Origins], [.. result.LoadedFiles], true, 0, dumpText, null);
    }

    private static void ApplyValue(
        Dictionary<Type, object> instances,
        Dictionary<ConfigPropertySpec, (object? Value, string Source)> originMap,
        ConfigPropertySpec spec,
        object? value,
        string source)
    {
        spec.Property.SetValue(instances[spec.ConfigType], value);
        originMap[spec] = (value, source);
    }

    private static ConfigLoadResult ErrorResult(string error) =>
        new([], [], [], true, 2, null, error);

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

    private static bool PathsEqual(string a, string b) =>
        string.Equals(
            Path.TrimEndingDirectorySeparator(a),
            Path.TrimEndingDirectorySeparator(b),
            OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
}
