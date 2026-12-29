namespace AlvorKit;

/// <summary>Resolves layered TOML files, dynamic directories, environment variables, and CLI overrides.</summary>
internal static class ConfigResolver
{
    /// <summary>Executes single-pass or two-pass resolution for <paramref name="schema"/> and returns the final result.</summary>
    internal static ConfigLoadResult Resolve(
        ConfigSchema schema,
        IReadOnlyList<ConfigTomlLayer> baseLayers,
        IReadOnlyList<(Func<ConfigLoadResult, string?> ResolveDir, string FileName, string SourceLabel)> dynamicLayers,
        ConfigCliParser.ParsedCli cli,
        IReadOnlyDictionary<string, string?> env)
    {
        if (cli.HelpRequested)
            return new([], [], [], true, 0, cli.HelpText, null);

        if (cli.ErrorMessage != null)
            return ErrorResult(cli.ErrorMessage);

        var pass1 = ResolvePass(schema, baseLayers, cli, env);

        if (pass1.ErrorMessage != null || dynamicLayers.Count == 0)
            return FinalizeResult(pass1, cli.DumpConfig);

        var expandedLayers = new List<ConfigTomlLayer>(baseLayers);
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

    private static ConfigLoadResult ResolvePass(
        ConfigSchema schema,
        IReadOnlyList<ConfigTomlLayer> baseLayers,
        ConfigCliParser.ParsedCli cli,
        IReadOnlyDictionary<string, string?> env)
    {
        var instances = new Dictionary<Type, object>();
        var originMap = new Dictionary<ConfigPropertySpec, (object? Value, string Source)>();
        var loadedFiles = new List<string>();
        var comparer = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
        var loadedFileSet = new HashSet<string>(comparer);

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

    private static bool PathsEqual(string a, string b) =>
        string.Equals(
            Path.TrimEndingDirectorySeparator(a),
            Path.TrimEndingDirectorySeparator(b),
            OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
}
