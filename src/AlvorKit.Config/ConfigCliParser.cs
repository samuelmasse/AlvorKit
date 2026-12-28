namespace AlvorKit;

/// <summary>Parses CLI arguments against a <see cref="ConfigSchema"/> using <see cref="System.CommandLine"/>.</summary>
internal static class ConfigCliParser
{
    internal record ParsedCli(
        bool HelpRequested,
        string? HelpText,
        string? ErrorMessage,
        string? ExplicitConfigPath,
        bool DumpConfig,
        List<(ConfigPropertySpec Spec, object? Value)> Values);

    /// <summary>Parses <paramref name="args"/> into typed property overrides or a help/error result.</summary>
    internal static ParsedCli Parse(string appDescription, ConfigSchema schema, string[] args)
    {
        var root = new RootCommand(appDescription);
        var configOption = new Option<string?>("--config")
        {
            Description = "Path to an explicit TOML configuration override file.",
        };
        var dumpOption = new Option<bool>("--dump-config")
        {
            Description = "Print effective configuration values with their source layers and exit.",
        };
        root.Options.Add(configOption);
        root.Options.Add(dumpOption);

        var boolOptions = new List<(ConfigPropertySpec Spec, Option<bool> Option)>();
        var listOptions = new List<(ConfigPropertySpec Spec, Option<string[]> Option)>();
        var stringOptions = new List<(ConfigPropertySpec Spec, Option<string?> Option)>();
        var arguments = new List<(ConfigPropertySpec Spec, Argument<string?> Argument)>();

        foreach (var spec in schema.Properties.Where(p => !p.IsArgument))
            RegisterOption(root, spec, boolOptions, listOptions, stringOptions);

        foreach (var spec in schema.Properties.Where(p => p.IsArgument).OrderBy(p => p.ArgumentOrder))
            RegisterArgument(root, spec, arguments);

        var parseResult = root.Parse(args);

        if (IsHelpRequested(args, parseResult))
        {
            var output = new StringWriter();
            var error = new StringWriter();
            var config = new InvocationConfiguration { Output = output, Error = error };
            parseResult.Invoke(config);
            return new(true, output.ToString(), null, null, false, []);
        }

        if (parseResult.Errors.Count > 0)
        {
            var msg = string.Join(Environment.NewLine, parseResult.Errors.Select(e => e.Message));
            return new(false, null, msg, null, false, []);
        }

        var values = new List<(ConfigPropertySpec Spec, object? Value)>();

        foreach (var (spec, opt) in boolOptions)
        {
            if (parseResult.GetResult(opt) is { Implicit: false })
                values.Add((spec, parseResult.GetValue(opt)));
        }

        foreach (var (spec, opt) in listOptions)
        {
            if (parseResult.GetResult(opt) is { Implicit: false })
                values.Add((spec, parseResult.GetValue(opt) ?? []));
        }

        foreach (var (spec, opt) in stringOptions)
        {
            if (parseResult.GetResult(opt) is not { Implicit: false })
                continue;

            var raw = parseResult.GetValue(opt) ?? string.Empty;

            if (!ConfigValueParser.TryParseString(raw, spec.Property.PropertyType, out var parsed, out var err))
                return new(false, null, $"Option '{spec.CliOptionName}': {err}.", null, false, []);

            values.Add((spec, parsed));
        }

        foreach (var (spec, arg) in arguments)
        {
            if (parseResult.GetResult(arg) is not { Implicit: false })
                continue;

            var raw = parseResult.GetValue(arg);

            if (raw == null)
                continue;

            if (!ConfigValueParser.TryParseString(raw, spec.Property.PropertyType, out var parsed, out var err))
                return new(false, null, $"Argument '{arg.Name}': {err}.", null, false, []);

            values.Add((spec, parsed));
        }

        var explicitConfig = parseResult.GetResult(configOption) is { Implicit: false }
            ? parseResult.GetValue(configOption)
            : null;
        var dumpConfig = parseResult.GetResult(dumpOption) is { Implicit: false } && parseResult.GetValue(dumpOption);
        return new(false, null, null, explicitConfig, dumpConfig, values);
    }

    private static void RegisterOption(
        RootCommand root,
        ConfigPropertySpec spec,
        List<(ConfigPropertySpec Spec, Option<bool> Option)> boolOptions,
        List<(ConfigPropertySpec Spec, Option<string[]> Option)> listOptions,
        List<(ConfigPropertySpec Spec, Option<string?> Option)> stringOptions)
    {
        var underlying = Nullable.GetUnderlyingType(spec.Property.PropertyType) ?? spec.Property.PropertyType;
        var helpText = BuildOptionDescription(spec);

        if (underlying == typeof(bool))
        {
            var opt = new Option<bool>(spec.CliOptionName) { Description = helpText };
            AddAlias(opt, spec.ShortAlias);
            root.Options.Add(opt);
            boolOptions.Add((spec, opt));
            return;
        }

        if (ConfigValueParser.IsStringSequence(spec.Property.PropertyType))
        {
            var opt = new Option<string[]>(spec.CliOptionName)
            {
                Description = helpText,
                AllowMultipleArgumentsPerToken = true,
            };
            AddAlias(opt, spec.ShortAlias);
            root.Options.Add(opt);
            listOptions.Add((spec, opt));
            return;
        }

        var strOpt = new Option<string?>(spec.CliOptionName) { Description = helpText };
        AddAlias(strOpt, spec.ShortAlias);
        root.Options.Add(strOpt);
        stringOptions.Add((spec, strOpt));
    }

    private static void RegisterArgument(
        RootCommand root,
        ConfigPropertySpec spec,
        List<(ConfigPropertySpec Spec, Argument<string?> Argument)> arguments)
    {
        var arg = new Argument<string?>(ConfigSchema.ToKebabCase(spec.TomlKey))
        {
            Description = BuildOptionDescription(spec),
            Arity = ArgumentArity.ZeroOrOne,
        };
        root.Arguments.Add(arg);
        arguments.Add((spec, arg));
    }

    private static void AddAlias(Option option, string? alias)
    {
        if (!string.IsNullOrWhiteSpace(alias))
            option.Aliases.Add(alias);
    }

    private static string BuildOptionDescription(ConfigPropertySpec spec)
    {
        var envNote = string.IsNullOrEmpty(spec.EnvVarName) ? string.Empty : $" [env: {spec.EnvVarName}]";
        return string.IsNullOrWhiteSpace(spec.Description) ? envNote.TrimStart() : spec.Description + envNote;
    }

    private static bool IsHelpRequested(string[] args, ParseResult parseResult)
    {
        if (parseResult.Action != null
            && string.Equals(parseResult.Action.GetType().Name, "HelpAction", StringComparison.Ordinal))
            return true;

        foreach (var arg in args)
        {
            if (arg == "--")
                break;

            if (arg is "-h" or "--help" or "-?")
                return true;
        }

        return false;
    }
}
