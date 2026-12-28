namespace AlvorKit;

/// <summary>Parses and strictly validates PascalCase TOML files against a <see cref="ConfigSchema"/>.</summary>
internal static class ConfigTomlReader
{
    /// <summary>Reads a TOML file and returns validated property assignments or an error message.</summary>
    internal static bool TryReadFile(
        string filePath,
        ConfigSchema schema,
        Type? scopedConfigType,
        out List<(ConfigPropertySpec Spec, object? Value)> values,
        out string? error)
    {
        var content = File.ReadAllText(filePath);
        return TryReadText(content, filePath, schema, scopedConfigType, out values, out error);
    }

    /// <summary>Parses TOML text and validates every section and key against <paramref name="schema"/>.</summary>
    internal static bool TryReadText(
        string tomlText,
        string sourceLabel,
        ConfigSchema schema,
        Type? scopedConfigType,
        out List<(ConfigPropertySpec Spec, object? Value)> values,
        out string? error)
    {
        values = [];
        error = null;

        if (!Toml.TryToModel<TomlTable>(tomlText, out var rootTable, out var diagnostics))
        {
            var first = diagnostics.FirstOrDefault();
            error = $"{sourceLabel}: invalid TOML syntax: {first}";
            return false;
        }

        foreach (var entry in rootTable)
        {
            if (entry.Value is TomlTable sectionTable)
            {
                if (!ReadTable(sectionTable, entry.Key, sourceLabel, schema, scopedConfigType, values, out error))
                    return false;

                continue;
            }

            if (!ReadProperty(null, entry.Key, entry.Value, sourceLabel, schema, scopedConfigType, values, out error))
                return false;
        }

        return true;
    }

    private static bool ReadTable(
        TomlTable table,
        string sectionName,
        string sourceLabel,
        ConfigSchema schema,
        Type? scopedConfigType,
        List<(ConfigPropertySpec Spec, object? Value)> values,
        out string? error)
    {
        error = null;

        foreach (var entry in table)
        {
            if (entry.Value is TomlTable)
            {
                error = $"{sourceLabel}: nested TOML table '[{sectionName}.{entry.Key}]' is not supported.";
                return false;
            }

            if (!ReadProperty(sectionName, entry.Key, entry.Value, sourceLabel, schema, scopedConfigType, values, out error))
                return false;
        }

        return true;
    }

    private static bool ReadProperty(
        string? sectionName,
        string key,
        object rawValue,
        string sourceLabel,
        ConfigSchema schema,
        Type? scopedConfigType,
        List<(ConfigPropertySpec Spec, object? Value)> values,
        out string? error)
    {
        var fullKey = string.IsNullOrEmpty(sectionName) ? key : $"{sectionName}.{key}";

        if (!TryResolveSpec(schema, scopedConfigType, sectionName, key, out var spec))
        {
            error = $"{sourceLabel}: unknown configuration key '{fullKey}'.";
            return false;
        }

        if (!ConfigValueParser.TryConvertTomlValue(rawValue, spec.Property.PropertyType, out var parsed, out var parseError))
        {
            error = $"{sourceLabel}: key '{fullKey}' has {parseError}.";
            return false;
        }

        values.Add((spec, parsed));
        error = null;
        return true;
    }

    private static bool TryResolveSpec(
        ConfigSchema schema,
        Type? scopedConfigType,
        string? sectionName,
        string key,
        [NotNullWhen(true)] out ConfigPropertySpec? spec)
    {
        if (scopedConfigType == null)
            return schema.TryGetByTomlKey(sectionName, key, out spec);

        var scopedSection = scopedConfigType.GetCustomAttribute<ConfigSectionAttribute>()?.Name;

        if (string.IsNullOrEmpty(sectionName))
        {
            if (schema.TryGetByTomlKey(scopedSection, key, out spec) && spec.ConfigType == scopedConfigType)
                return true;

            spec = null;
            return false;
        }

        if (scopedSection != null
            && string.Equals(sectionName, scopedSection, StringComparison.Ordinal)
            && schema.TryGetByTomlKey(sectionName, key, out spec)
            && spec.ConfigType == scopedConfigType)
        {
            return true;
        }

        spec = null;
        return false;
    }
}
