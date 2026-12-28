namespace AlvorKit;

/// <summary>Describes one reflected configuration property and its derived TOML, environment, and CLI names.</summary>
public record ConfigPropertySpec(
    Type ConfigType,
    PropertyInfo Property,
    string? SectionName,
    string TomlKey,
    string EnvVarName,
    string CliOptionName,
    string? ShortAlias,
    string Description,
    string? ValidValuesHint,
    bool IsSecret,
    bool IsArgument,
    int ArgumentOrder,
    object? DefaultValue);
