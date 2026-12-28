namespace AlvorKit;

/// <summary>
/// Serializes, parses, and atomically materializes commented PascalCase TOML files for a configuration record.
/// </summary>
public static class TomlConfigStore<TConfig> where TConfig : class, new()
{
    /// <summary>Formats <paramref name="config"/> as commented PascalCase TOML with top instructions and a reference block.</summary>
    public static string Serialize(TConfig config, TomlConfigDocumentHeader header)
    {
        var schema = new ConfigSchema([typeof(TConfig)], string.Empty);
        var sb = new StringBuilder();
        sb.Append("# ").AppendLine(header.Title);
        sb.AppendLine("#");

        foreach (var line in header.IntroLines)
            sb.Append("# ").AppendLine(line);

        foreach (var spec in schema.Properties)
        {
            sb.AppendLine();

            if (!string.IsNullOrWhiteSpace(spec.Description))
                sb.Append("# ").AppendLine(spec.Description);

            var value = spec.Property.GetValue(config);
            sb.Append(spec.TomlKey).Append(" = ").AppendLine(ConfigValueParser.FormatTomlLiteral(value));
        }

        AppendReference(sb, header.ReferenceHeading, schema);
        return sb.ToString();
    }

    /// <summary>Attempts to parse a TOML string into <typeparamref name="TConfig"/>, applying defaults for omitted keys.</summary>
    public static bool TryParse(string tomlText, string sourceLabel, [NotNullWhen(true)] out TConfig? config, out string? error)
    {
        config = null;
        var schema = new ConfigSchema([typeof(TConfig)], string.Empty);

        if (!ConfigTomlReader.TryReadText(tomlText, sourceLabel, schema, typeof(TConfig), out var values, out error))
            return false;

        var instance = new TConfig();

        foreach (var (spec, val) in values)
            spec.Property.SetValue(instance, val);

        config = instance;
        return true;
    }

    /// <summary>Atomically writes <paramref name="config"/> to <paramref name="filePath"/>.</summary>
    public static void Save(string filePath, TConfig config, TomlConfigDocumentHeader header) =>
        AtomicFile.WriteAllText(filePath, Serialize(config, header));

    /// <summary>
    /// Loads <paramref name="filePath"/> when present, or returns <paramref name="defaults"/> and optionally materializes it.
    /// </summary>
    public static TConfig LoadOrCreate(
        string filePath,
        TConfig defaults,
        TomlConfigDocumentHeader header,
        bool materializeIfMissing)
    {
        if (File.Exists(filePath))
        {
            var text = File.ReadAllText(filePath);

            if (TryParse(text, filePath, out var loaded, out var error))
                return loaded;

            throw new InvalidOperationException(error ?? $"Failed to parse configuration file '{filePath}'.");
        }

        if (materializeIfMissing)
            Save(filePath, defaults, header);

        return defaults;
    }

    private static void AppendReference(StringBuilder sb, string heading, ConfigSchema schema)
    {
        sb.AppendLine();
        sb.AppendLine("# ============================================================================");
        sb.Append("# Reference: ").AppendLine(heading);
        sb.AppendLine("# ============================================================================");
        sb.AppendLine("#");

        var maxKeyLen = schema.Properties.Count == 0
            ? 12
            : schema.Properties.Max(p => FormatKeyLabel(p).Length);

        foreach (var spec in schema.Properties)
        {
            var keyLabel = FormatKeyLabel(spec).PadRight(maxKeyLen);
            var hint = BuildHint(spec);
            sb.Append("# ").Append(keyLabel).Append(" : ").AppendLine(hint);
        }
    }

    private static string FormatKeyLabel(ConfigPropertySpec spec) => spec.TomlKey;

    private static string BuildHint(ConfigPropertySpec spec)
    {
        var defaultText = ConfigValueParser.FormatDisplay(spec.DefaultValue, spec.IsSecret);

        if (!string.IsNullOrWhiteSpace(spec.ValidValuesHint))
            return $"{spec.ValidValuesHint} (default {defaultText}).";

        var underlying = Nullable.GetUnderlyingType(spec.Property.PropertyType) ?? spec.Property.PropertyType;

        if (underlying.IsEnum)
        {
            var names = string.Join(", ", Enum.GetNames(underlying).Select(n => $"\"{n}\""));
            return $"One of {names} (default {defaultText}).";
        }

        if (underlying == typeof(bool))
            return $"true or false (default {defaultText}).";

        if (!string.IsNullOrWhiteSpace(spec.Description))
            return $"{spec.Description} (default {defaultText}).";

        return $"Default {defaultText}.";
    }
}
