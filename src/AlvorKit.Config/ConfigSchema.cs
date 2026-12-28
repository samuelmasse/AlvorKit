namespace AlvorKit;

/// <summary>Reflects configuration record types into a collision-checked property schema.</summary>
public class ConfigSchema
{
    private readonly Type[] configTypes;
    private readonly ConfigPropertySpec[] properties;
    private readonly Dictionary<string, ConfigPropertySpec> byTomlKey;
    private readonly Dictionary<string, ConfigPropertySpec> byEnvVar;
    private readonly Dictionary<string, ConfigPropertySpec> byCliName;

    /// <summary>Gets all registered configuration record types.</summary>
    public IReadOnlyList<Type> ConfigTypes => configTypes;

    /// <summary>Gets all reflected properties across every registered configuration record.</summary>
    public IReadOnlyList<ConfigPropertySpec> Properties => properties;

    /// <summary>Builds a schema for <paramref name="types"/> using <paramref name="envPrefix"/>.</summary>
    public ConfigSchema(ReadOnlySpan<Type> types, string envPrefix)
    {
        configTypes = [.. types];
        var specs = new List<ConfigPropertySpec>();
        byTomlKey = [];
        byEnvVar = [with(StringComparer.OrdinalIgnoreCase)];
        byCliName = [with(StringComparer.OrdinalIgnoreCase)];
        var normalizedPrefix = NormalizeEnvPrefix(envPrefix);

        foreach (var type in configTypes)
            RegisterType(type, normalizedPrefix, specs);

        properties = [.. specs];
    }

    /// <summary>Looks up a property specification by optional TOML section and PascalCase key.</summary>
    public bool TryGetByTomlKey(string? sectionName, string key, [NotNullWhen(true)] out ConfigPropertySpec? spec)
    {
        var fullKey = string.IsNullOrEmpty(sectionName) ? key : $"{sectionName}.{key}";
        return byTomlKey.TryGetValue(fullKey, out spec);
    }

    /// <summary>Converts a PascalCase C# identifier into kebab-case (for example, <c>StartMap</c> to <c>start-map</c>).</summary>
    public static string ToKebabCase(string pascalName) => ConvertIdentifier(pascalName, '-', false);

    /// <summary>Converts a PascalCase C# identifier into SCREAMING_SNAKE_CASE.</summary>
    public static string ToScreamingSnake(string pascalName) => ConvertIdentifier(pascalName, '_', true);

    private void RegisterType(Type type, string normalizedPrefix, List<ConfigPropertySpec> specs)
    {
        var defaults = CreateDefaults(type);
        var section = type.GetCustomAttribute<ConfigSectionAttribute>()?.Name;
        var props = type.GetProperties(BindingFlags.Instance | BindingFlags.Public);

        foreach (var prop in props)
        {
            if (!prop.CanRead || !prop.CanWrite || prop.GetIndexParameters().Length > 0)
                continue;

            var optionAttr = prop.GetCustomAttribute<ConfigOptionAttribute>();
            var argAttr = prop.GetCustomAttribute<ConfigArgumentAttribute>();
            var tomlKey = prop.Name;
            var fullTomlKey = string.IsNullOrEmpty(section) ? tomlKey : $"{section}.{tomlKey}";
            var envStem = string.IsNullOrEmpty(section)
                ? ToScreamingSnake(prop.Name)
                : $"{ToScreamingSnake(section)}_{ToScreamingSnake(prop.Name)}";
            var envVarName = string.IsNullOrEmpty(normalizedPrefix) ? envStem : $"{normalizedPrefix}_{envStem}";
            var cliOptionName = string.IsNullOrEmpty(section)
                ? $"--{ToKebabCase(prop.Name)}"
                : $"--{ToKebabCase(section)}-{ToKebabCase(prop.Name)}";
            var shortAlias = NormalizeShortAlias(optionAttr?.Alias);
            var description = optionAttr?.Description ?? argAttr?.Description ?? string.Empty;
            var spec = new ConfigPropertySpec(
                type,
                prop,
                section,
                tomlKey,
                envVarName,
                cliOptionName,
                shortAlias,
                description,
                optionAttr?.ValidValuesHint,
                optionAttr?.Secret ?? false,
                argAttr != null,
                argAttr?.Order ?? 0,
                prop.GetValue(defaults));

            if (!byTomlKey.TryAdd(fullTomlKey, spec))
                throw new InvalidOperationException($"Duplicate TOML config key '{fullTomlKey}' on '{type.Name}.{prop.Name}'.");

            if (!byEnvVar.TryAdd(envVarName, spec))
                throw new InvalidOperationException($"Duplicate environment variable '{envVarName}' on '{type.Name}.{prop.Name}'.");

            if (!spec.IsArgument)
            {
                RegisterCliName(cliOptionName, type, prop, spec, false);

                if (shortAlias != null)
                    RegisterCliName(shortAlias, type, prop, spec, true);
            }

            specs.Add(spec);
        }
    }

    private void RegisterCliName(string name, Type type, PropertyInfo prop, ConfigPropertySpec spec, bool isAlias)
    {
        var kind = isAlias ? "CLI alias" : "CLI option";

        if (IsReservedCliName(name))
            throw new InvalidOperationException($"{kind} '{name}' on '{type.Name}.{prop.Name}' conflicts with a reserved built-in option.");

        if (!byCliName.TryAdd(name, spec))
            throw new InvalidOperationException($"Duplicate {kind} '{name}' on '{type.Name}.{prop.Name}'.");
    }

    private static bool IsReservedCliName(string name) =>
        name.Equals("--config", StringComparison.OrdinalIgnoreCase)
        || name.Equals("--dump-config", StringComparison.OrdinalIgnoreCase)
        || name.Equals("--help", StringComparison.OrdinalIgnoreCase)
        || name.Equals("-h", StringComparison.OrdinalIgnoreCase)
        || name.Equals("-?", StringComparison.OrdinalIgnoreCase)
        || name.Equals("--version", StringComparison.OrdinalIgnoreCase);

    private static string? NormalizeShortAlias(string? alias)
    {
        if (string.IsNullOrWhiteSpace(alias))
            return null;

        var trimmed = alias.Trim();
        return trimmed.StartsWith('-') ? trimmed : $"-{trimmed}";
    }

    internal static object CreateDefaults(Type type)
    {
        var ctor = type.GetConstructor(Type.EmptyTypes)
            ?? throw new InvalidOperationException(
                $"Config record '{type.FullName}' must declare a parameterless constructor.");
        return ctor.Invoke([]);
    }

    private static string NormalizeEnvPrefix(string prefix)
    {
        if (string.IsNullOrWhiteSpace(prefix))
            return string.Empty;

        return prefix.Trim().TrimEnd('_').ToUpperInvariant();
    }

    private static string ConvertIdentifier(string name, char separator, bool upper)
    {
        var sb = new StringBuilder(name.Length + 8);

        for (var i = 0; i < name.Length; i++)
        {
            var c = name[i];

            if (char.IsUpper(c) && i > 0)
            {
                var prev = name[i - 1];
                var nextIsLower = i + 1 < name.Length && char.IsLower(name[i + 1]);

                if (char.IsLower(prev) || char.IsDigit(prev) || (char.IsUpper(prev) && nextIsLower))
                    sb.Append(separator);
            }

            sb.Append(upper ? char.ToUpperInvariant(c) : char.ToLowerInvariant(c));
        }

        return sb.ToString();
    }
}
